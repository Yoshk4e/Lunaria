using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player.Gameplay;

internal sealed class ProgressionHooks :
    IGameplayHook<HousePurchased>,
    IGameplayHook<HouseUpgraded>,
    IGameplayHook<MotiveAcquired>,
    IGameplayHook<ItemAcquired>,
    IGameplayHook<ItemUsed>,
    IGameplayHook<StaminaSpent>,
    IGameplayHook<DungeonCleared>,
    IGameplayHook<WantedCleared>,
    IGameplayHook<CollectionGathered>,
    IGameplayHook<ObservationCompleted>,
    IGameplayHook<TeleportUnlocked>,
    IGameplayHook<SubRegionVisited>,
    IGameplayHook<CharacterLeveled>,
    IGameplayHook<CharactersAcquired>,
    IGameplayHook<TeamLevelChanged>,
    IGameplayHook<RoleLoggedIn>,
    IGameplayHook<AttendanceChanged>,
    IGameplayHook<CreatureAcquired>,
    IGameplayHook<BattleCompleted>,
    IGameplayHook<TaskProgressed>
{
    public void Handle(Player p, AttendanceChanged e, PlayerChanges changes)
    {
        p.RecordBigMonthCardAttendance();
        ReconcileAttendance(p, changes);
    }

    public void Handle(Player p, BattleCompleted e, PlayerChanges changes)
    {
        p.RecordTaskEvent(ServerTarget.CompleteBattle, e.BattleId);
        p.GrantBattleTrust(e.Type, e.Members);

        if (e.Type == Msg.EBattleType.EnmBattleTypeExpose)
            p.RecordProgress(p.Assets.Unlocks.CountEvents(GlobalEventSub.ExposeSucc), count: 1);
    }

    public void Handle(Player p, CharacterLeveled e, PlayerChanges changes) => ReconcileCharacters(p, changes);

    public void Handle(Player p, CharactersAcquired e, PlayerChanges changes)
    {
        p.Skills.GrantStarter(p.Characters);
        foreach (var character in e.Characters) p.UnlockCharacterIcons(character.CharacterId);
        ReconcileCharacters(p, changes);
    }

    public void Handle(Player p, CollectionGathered e, PlayerChanges changes)
    {
        if (p.Assets.Collections.Get(e.Cfg)?.CollectionDropId > 0)
            p.RecordProgress(p.Assets.Unlocks.CountEvents(GlobalEventSub.OpenTreasureBoxTotal), 1);

        if (e.CollectionType >= 0)
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.CollectItemType, (ulong)e.CollectionType), count: 1);
        RefreshExploration(p, changes, p.RegionProgress.RecordGather(e.Block, e.Cfg));
    }

    public void Handle(Player p, CreatureAcquired e, PlayerChanges changes) => RefreshExploration(p, changes);

    public void Handle(Player p, ObservationCompleted e, PlayerChanges changes) => RefreshExploration(p, changes);

    public void Handle(Player p, DungeonCleared e, PlayerChanges changes)
    {
        p.GrantDungeonTrust(e.DungeonId, e.Count, e.Members ?? p.CurrentTeamMembers());
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.DungeonCount, e.DungeonId), count: e.Count);

        if (p.Assets.Dungeons.Dungeon(e.DungeonId) is { } dungeon)
        {
            var kind = p.Assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!.Type;
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.DungeonTypeCount, (uint)kind), count: e.Count);
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.DungeonTypeIdCount, dungeon.DungeonTypeId), count: e.Count);

            if (e.FirstClear)
                p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.DungeonTypeIdFirstPassCount, dungeon.DungeonTypeId), count: 1);
        }
    }

    public void Handle(Player p, HousePurchased e, PlayerChanges changes)
    {
        p.NotifyFurnitureInventory();
        p.RecordProgress(p.Assets.Unlocks.CountEvents(GlobalEventSub.AddHouseAny), count: 1);
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.AddHouse, e.HouseId), count: 1);
    }

    public void Handle(Player p, HouseUpgraded e, PlayerChanges changes) =>
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.AddHouse, e.HouseId), count: 1);

    public void Handle(Player p, ItemAcquired e, PlayerChanges changes)
    {
        if (e.Count == 0 || p.Assets.Items.Get(e.ItemId) is not { } item) return;

        p.OnMemoryItemAcquired(e.ItemId, e.Count);

        if (item.AutoUse && (ItemUseType)item.UseType == ItemUseType.AddCoin && p.Assets.Items.MoneyTypeOf(e.ItemId) is { } currency)
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.CurrencyGainTotal, checked((uint)currency))
                .Concat(p.Assets.Unlocks.CountEvents(GlobalEventSub.CurrencyGainTotal)), e.Count);

        if (p.Assets.Items.ItemTypeOf(e.ItemId) is { } itemType)
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.AddItemType, (ulong)itemType), e.Count);
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.AddItemShowType, (ulong)item.ShowType), e.Count);
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.AddItemCount, e.ItemId), e.Count);

        if ((ItemUseType)item.UseType == ItemUseType.AddEquipment && item.Param.Count > 0)
        {
            var tid = item.Param[0];
            p.RecordCompendiumAcquisition([tid]);
            var type = p.Assets.Equipment.IsMain(tid) ? GlobalEventSub.GainMainEquip : GlobalEventSub.GainSubEquip;
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(type, p.Assets.Equipment.Level(tid)), e.Count);
        }
    }

    public void Handle(Player p, ItemUsed e, PlayerChanges changes)
    {
        if (p.Assets.Items.ItemTypeOf(e.ItemId) is { } itemType)
            p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.UseItemType, (ulong)itemType), e.Count);
    }

    public void Handle(Player p, MotiveAcquired e, PlayerChanges changes)
    {
        p.Profiles.RecordMotives(p.Motives.All.Select(motive => motive.ItemId));
        p.RecordProgress(p.Assets.Unlocks.MotiveTypeEvents(p.Assets.Motives.Identity(e.MotiveId)), e.Count);
        p.RecordProgress(p.Assets.Unlocks.MotiveRareEvents(p.Assets.Motives.Rarity(e.MotiveId)), e.Count);
    }

    public void Handle(Player p, RoleLoggedIn e, PlayerChanges changes)
    {
        p.RefreshSignInAttendance();
        // Count every login even after the lifetime login goal is complete.
        p.RecordProgress(p.Assets.Unlocks.LoginEvents(), count: 1);
        ReconcileLevels(p, changes);
        ReconcileCharacters(p, changes);
        ReconcileAttendance(p, changes);
        RefreshExploration(p, changes);
    }

    public void Handle(Player p, StaminaSpent e, PlayerChanges changes) =>
        p.RecordProgress(p.Assets.Unlocks.CountEvents(GlobalEventSub.StaminaCost)
            .Concat(p.Assets.Unlocks.ArgEvents(GlobalEventSub.StaminaCost, (uint)StaminaType.Common)), e.Amount);

    public void Handle(Player p, TaskProgressed e, PlayerChanges changes)
    {
        var progress = e.Progress;
        if (!progress.Recorded) return;

        p.OnAffinityTaskProgress(progress);
        p.RefreshHuntProgress();
        p.SettleLevelMilestones();

        foreach (var step in progress.PassedSteps)
        {
            p.RecordProgress(p.Assets.Unlocks.StepEvents(step), count: 1);
        }

        if (progress.TaskCompleted)
            p.RecordProgress(p.Assets.Unlocks.TaskEvents(progress.TaskId), count: 1);
        ReconcileLevels(p, changes);
        if (progress.PassedSteps.Count > 0) RefreshExploration(p, changes);
    }

    public void Handle(Player p, TeamLevelChanged e, PlayerChanges changes) => ReconcileLevels(p, changes);

    public void Handle(Player p, TeleportUnlocked e, PlayerChanges changes)
    {
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.TeleportPoint, e.PointId), count: 1);
        RefreshExploration(p, changes);
    }

    public void Handle(Player p, SubRegionVisited e, PlayerChanges changes) => RefreshExploration(p, changes);

    public void Handle(Player p, WantedCleared e, PlayerChanges changes)
    {
        p.RecordProgress(p.Assets.Unlocks.CountEvents(GlobalEventSub.WantedPosterFinish), count: 1);
        p.RecordProgress(p.Assets.Unlocks.ArgEvents(GlobalEventSub.WantedPosterFinish, e.EntryId), count: 1);
    }

    // Do not add lifetime totals to daily counters during reconciliation.
    private static void EnsureAtLeast(Player p, PlayerChanges changes, EventRequirement rule, uint target)
    {
        p.GlobalEvents.SetAtLeast(rule.SubType, rule.Args, target);
        p.RefreshGlobalUnlocks();
    }

    private static void ReconcileLevels(Player p, PlayerChanges changes)
    {
        foreach (var id in p.Assets.Unlocks.EventsOfSubType(GlobalEventSub.PlayerLv))
        {
            EnsureAtLeast(p, changes, id, p.Progress.TeamLevel);
        }

        foreach (var id in p.Assets.Unlocks.EventsOfSubType(GlobalEventSub.WorldLv))
        {
            EnsureAtLeast(p, changes, id, p.Progress.EarnedWorldLevel);
        }
    }

    private static void ReconcileCharacters(Player p, PlayerChanges changes)
    {
        foreach (var id in p.Assets.Unlocks.EventsOfSubType(GlobalEventSub.RoleLvUp))
        {
            if (UnlockAssets.FirstNumericArg(id) is > 0 and var level)
                EnsureAtLeast(p, changes, id, (uint)p.Characters.All.Count(c => c.Level >= level));
        }
    }

    private static void ReconcileAttendance(Player p, PlayerChanges changes)
    {
        foreach (var id in p.Assets.Unlocks.EventsOfSubType(GlobalEventSub.PlayerLoginDays))
        {
            EnsureAtLeast(p, changes, id, p.SignIn.AttendanceDays);
        }
    }

    private static void RefreshExploration(Player p, PlayerChanges changes, IReadOnlyList<ulong>? gathered = null)
    {
        var moved = p.RecalculateRegionProgress().Union(gathered ?? []).ToList();
        var unlocked = p.RegionProgress.DrainUnlocked();

        foreach (var id in unlocked)
        {
            changes.Add(new SCUnlockSubRegionNtf { SubRegionId = id });
        }

        foreach (var id in moved.Union(unlocked))
        {
            if (p.RegionProgress.ToSubRegionUpdate(id) is { } update) changes.Add(update);
        }

        p.RefreshWindRoads();

        foreach (var id in p.Assets.Unlocks.EventsOfSubType(GlobalEventSub.SubRegionProgress))
        {
            if (UnlockAssets.FirstNumericArg(id) is > 0 and <= uint.MaxValue and var percent)
                EnsureAtLeast(p, changes, id, p.RegionProgress.SubRegionsAtPercent((uint)percent));
        }
    }
}
