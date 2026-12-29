using Lunaria.Game.Logging;
using Lunaria.Game.Collections;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed record CollectionOutcome(OneCollectionData Item, RewardDelivery Delivery, int CollectType);

public sealed partial class Player
{
    public IReadOnlyList<OneCollectionData> GetCollections(IEnumerable<ulong> blockIds, bool skipDynamic, DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);
        var blocks = blockIds.ToHashSet();
        UnlockCollections(blocks.SelectMany(assets.Collections.WorldObjects));
        var nodes = blocks.SelectMany(block => Collections.ListBlock(block, now));

        if (!skipDynamic)
            // Quest placements name their world, while the client requests every map of that world.
            nodes = nodes.Concat(ActiveTaskCollections().Where(task => blocks.Any(block => TaskManager.MatchesMap(task.MapId, block)))
                .Select(task => Collections.Get(task.Id)!));

        if (!skipDynamic)
            nodes = nodes.Concat(Collections.BattleChests(blocks));

        return nodes.DistinctBy(node => node.Uniq)
            .Select(node => Collections.IsTaskObject(node.Uniq) || Collections.IsBattleChest(node.Uniq)
                ? Collections.ToOneCollectionData(node)
                // Lua reconstructs static placements from its table; the list only needs identity and current state.
                : new OneCollectionData { UniqId = node.Uniq, Status = node.Status })
            .ToList();
    }

    /// <summary>A quest collectable exists while its task runs one of its steps, on the map it was placed on.</summary>
    private bool IsTaskCollectionActive(TaskCollection task) =>
        Tasks.Processing.TryGetValue((task.TaskType, task.TaskId), out var state)
        && state.IsActivated
        && task.CoversStep(state.CurrentStep.StepId)
        && TaskManager.MatchesMap(task.MapId, Map.MapId);

    private IEnumerable<TaskCollection> ActiveTaskCollections() =>
        assets.Collections.TaskCollections.Where(IsTaskCollectionActive).OrderBy(task => task.Id);

    /// <summary>
    /// Shows or removes the quest collectables of tasks whose step changed. Collected objects are left to the client,
    /// which destroys them itself after the collect animation.
    /// </summary>
    public SCCollectionDataNtf? TaskCollectionChanges(IEnumerable<(uint Type, uint Id)> tasks)
    {
        var touched = tasks.ToHashSet();
        var ntf = new SCCollectionDataNtf();

        foreach (var task in assets.Collections.TaskCollections.Where(t => touched.Contains((t.TaskType, t.TaskId))).OrderBy(t => t.Id))
        {
            var node = Collections.Get(task.Id)!;

            if (IsTaskCollectionActive(task))
                ntf.NtfList.Add(Collections.ToOneCollectionData(node));
            else if (node.Status is not (EnmCollectionStatus.EcsCollected or EnmCollectionStatus.EcsDestroyed))
                ntf.DeleteUid.Add(task.Id);
        }

        return ntf.NtfList.Count > 0 || ntf.DeleteUid.Count > 0 ? ntf : null;
    }

    /// <summary>Objects sealed by a step of these tasks that is now behind the player.</summary>
    public SCCollectionDataNtf? TaskCollectionUnlocks(IEnumerable<(uint Type, uint Id)> tasks) =>
        UnlockCollections(tasks.Distinct().SelectMany(task => assets.Tasks.Steps(task.Type, task.Id))
            .SelectMany(step => assets.Collections.LockedObjects(CollectUnlockType.TaskStepFinish, step)));

    private SCCollectionDataNtf? UnlockCollections(IEnumerable<PWorldCollectObjTable> objects)
    {
        var ntf = new SCCollectionDataNtf();

        foreach (var row in objects.Where(MeetsUnlockCondition))
        {
            if (Collections.Unlock(row.Id, UtcNow) is { } node)
                ntf.NtfList.Add(Collections.ToOneCollectionData(node));
        }

        return ntf.NtfList.Count > 0 ? ntf : null;
    }

    private bool MeetsUnlockCondition(PWorldCollectObjTable row) => row.CollectUnlockType switch {
        CollectUnlockType.BattleWin => row.UnlockParam.Any(cluster => Battles.PatrolCooldownEnds.ContainsKey((long)cluster)),
        // Every sealing step belongs to a POI quest.
        CollectUnlockType.TaskStepFinish => row.UnlockParam.Any(step => IsStepBehind(TaskAssets.POIQuest, step)),
        CollectUnlockType.LockPicking => row.UnlockParam.Any(instance => LockPicking.Save.CompletedLocks.Contains((uint)instance)),
        _ => false
    };

    private bool IsStepBehind(uint type, ulong step)
    {
        var task = assets.Tasks.TaskOfStep(type, step);

        if (task == 0)
            return false;

        return Tasks.IsFinished(type, task)
               || Tasks.Processing.TryGetValue((type, task), out var state)
               && assets.Tasks.StepIndex(type, task, state.CurrentStep.StepId) > assets.Tasks.StepIndex(type, task, step);
    }

    /// <summary>The client only re-lists a block when it loads it, so respawned objects are pushed.</summary>
    public SCCollectionDataNtf? RespawnedCollections(DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);
        var revived = Collections.RefreshDue(now);

        if (revived.Count == 0)
            return null;

        var ntf = new SCCollectionDataNtf();
        ntf.NtfList.AddRange(revived.Select(Collections.ToOneCollectionData));
        return ntf;
    }

    /// <summary>Latest state of an object, sent with refusals so the client does not stay in the opening state.</summary>
    public OneCollectionData? CollectionData(ulong uniq) =>
        Collections.Get(uniq) is { } node ? Collections.ToOneCollectionData(node) : null;

    public (int Code, CollectionOutcome? Outcome) Collect(ulong uniq, ENU_COLLECTION_OP op, DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);

        if (op is not (ENU_COLLECTION_OP.EnCollectionOpCollect or ENU_COLLECTION_OP.EnCollectionOpDestroy))
            return ((int)EnmTextCode.EnmTextCollectionOpIlegal, null);

        if (Collections.Get(uniq) is null)
            return ((int)EnmTextCode.EnmTextCollectionNoData, null);

        Collections.TryRefreshOne(uniq, now);

        if (Collections.Get(uniq) is not { Status: EnmCollectionStatus.EcsCanCollect } node)
            return ((int)EnmTextCode.EnmTextCollectionAlreadyOp, null);

        if (!CanReachCollection(node))
            return ((int)EnmTextCode.EnmTextCollectionCondUnmeet, null);

        if (op == ENU_COLLECTION_OP.EnCollectionOpDestroy)
        {
            var (destroyCode, destroyed) = Collections.ApplyDestroyed(uniq, now);

            if (destroyCode != 0 || destroyed is null)
                return (destroyCode, null);

            return (0, new CollectionOutcome(
                Collections.ToOneCollectionData(destroyed),
                RewardDelivery.Empty,
                assets.Collections.Get(destroyed.Cfg)?.CollectionType ?? 0));
        }

        // A missing definition is not an empty random roll. Keep the node and quota intact.
        if (!assets.Collections.CanResolveRewards(node.Cfg))
        {
            Log.Flag("collection {Uniq} refused: rewards of template {Cfg} cannot be resolved", uniq, node.Cfg);
            return ((int)EnmTextCode.EnmTextCollectionCondUnmeet, null);
        }

        var template = assets.Collections.Get(node.Cfg)!;
        var staminaCode = CheckCollectionStamina(template, now);

        if (staminaCode != 0)
            return (staminaCode, null);

        var quota = Limits.Consume(assets.Collections.RewardLimitGroup(node.Cfg), count: 1, now);

        if (quota != 0)
            return (quota, null);

        SpendCollectionStamina(template, now);

        var delivery = GrantRewards(assets.Collections.Rewards(node.Cfg, RandomSources.Loot), EnmItemReason.EnmItemChangeCollect);

        var (collectCode, collected) = Collections.ApplyCollected(uniq, now);

        if (collectCode != 0 || collected is null)
            return (collectCode, null);

        if (template.LiquidRestore is { } liquid && AddCurrentTeamLiquid(liquid.Element, liquid.Amount))
            Gameplay.Publish(new LiquidChanged());

        if (Memories.Save.TrackedCore == uniq) Memories.SetTrack(0);

        Gameplay.Publish(new CollectionGathered(assets.Collections.Get(collected.Cfg)?.CollectionType ?? 0, collected.Cfg, collected.Block));

        return (0, new CollectionOutcome(
            Collections.ToOneCollectionData(collected),
            delivery,
            assets.Collections.Get(collected.Cfg)?.CollectionType ?? 0));
    }

    private bool CanReachCollection(CollectionState node)
    {
        if (assets.Collections.TaskCollection(node.Uniq) is { } task)
        {
            if (!IsTaskCollectionActive(task))
            {
                Log.Flag("collection {Uniq} refused: task {TaskType} {TaskId} is not on steps {Start}-{End} of map {TaskMap} (map {Map})",
                    node.Uniq, task.TaskType, task.TaskId, task.StepStart, task.StepEnd, task.MapId, Map.MapId);
                return false;
            }
        } else
        {
            var level = assets.Maps.Map(node.Block)?.LevelPath;

            if (node.Block != Map.MapId && (string.IsNullOrEmpty(level) || level != assets.Maps.Map(Map.MapId)?.LevelPath))
            {
                Log.Flag("collection {Uniq} refused: block {Block} is not on map {Map} ({Phase})", node.Uniq, node.Block, Map.MapId,
                    Map.Phase);
                return false;
            }
        }

        // Synced positions lag behind absorption, so the server's interaction range is the minimum radius.
        var range = Math.Max(assets.Collections.Radius(node.Cfg, assets.GlobalConfig.UnlockCollectionRange),
            assets.GlobalConfig.UnlockCollectionRange);
        var at = Map.Position;
        var dx = (double)at.X - node.X;
        var dy = (double)at.Y - node.Y;
        var dz = (double)at.Z - node.Z;

        if (dx * dx + dy * dy + dz * dz <= (double)range * range)
            return true;

        Log.Flag("collection {Uniq} refused: distance {Distance:F0} exceeds range {Range}",
            node.Uniq, Math.Sqrt(dx * dx + dy * dy + dz * dz), range);
        return false;
    }

    private int CheckCollectionStamina(PCollectionTable template, DateTimeOffset now)
    {
        if (template.StaminaCost == 0)
            return 0;

        if (template.StaminaType == StaminaType.IntelCenter)
        {
            IntelRiskData();
            return IntelRisk.CheckSpend(template.StaminaCost);
        }

        if (template.StaminaType != StaminaType.Common)
        {
            Log.Flag("collection template {Template} uses unavailable stamina type {StaminaType}", template.Id, template.StaminaType);
            return (int)EnmTextCode.EnmTextCmdForbiddenByServer;
        }

        if (Progress.Regenerate(now) > 0)
            Gameplay.Publish(new StaminaChanged(Progress.Stamina));
        return template.StaminaCost <= Progress.Stamina ? 0 : (int)EnmTextCode.EnmTextStaminaNotEnough;
    }

    private void SpendCollectionStamina(PCollectionTable template, DateTimeOffset now)
    {
        if (template.StaminaType == StaminaType.IntelCenter)
        {
            IntelRisk.Spend(template.StaminaCost);
            _changes.Add(IntelRiskNotification());

            RecordProgress(
                assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCost).Concat(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCostTotal)),
                template.StaminaCost);
        }
        else if (template.StaminaCost > 0)
        {
            if (Progress.SpendStamina(checked((int)template.StaminaCost), now) != 0)
                throw new InvalidOperationException("Collection stamina changed after validation.");

            Gameplay.Publish(new StaminaSpent(template.StaminaCost));
        }
    }
}
