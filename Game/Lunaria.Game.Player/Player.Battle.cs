using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Battle;
using Lunaria.Game.Logging;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private IReadOnlyList<ulong> _battleTrustMembers = [];
    // Queued snapshots can still name the team that a scenario has just replaced.
    [Untracked] private readonly HashSet<ulong> _battleParticipants = [];
    public bool IsBattleParticipant(ulong instanceId) => Battles.Current is not null && _battleParticipants.Contains(instanceId);
    public Lunaria.Game.Battle.BattleSession? CurrentBattle => Battles.Current;
    /// <summary>Patrol clusters still cooling down, as SC_PATROL_MONSTER_RES lists them.</summary>
    public IReadOnlyList<long> PatrolCooldowns =>
        Battles.PatrolCooldownEnds.Where(pair => pair.Value > UtcNow).Select(pair => pair.Key).ToArray();

    public int EnterBattle(CSEnterBattle request)
    {
        using var operationTime = BeginOperation();
        var type = request.BattleType;
        var fieldId = request.BattleFieldId;
        var instanceId = request.BattleInstId;
        var monsterFrom = request.MonsterFromType;
        var playId = request.BattlePlayId;
        if (!ValidBattleBlackboard(type, request.BlackboardGroup)) return (int)EnmTextCode.EnmTextWrongParam;
        if (!BattleContextMatches(type, fieldId, "entry")) return (int)EnmTextCode.EnmTextBattleStateNotMatch;

        // An Abyss battle is played under its layer row. The run id only tags the battle logs.
        if (type == EBattleType.EnmBattleTypeAbyss && AbyssLayerId != playId)
        {
            Log.Flag("battle entry refused for Abyss field {BattleFieldId}: play {PlayId} is not layer {LayerId}", fieldId, playId, AbyssLayerId);
            return (int)EnmTextCode.EnmTextBattleStateNotMatch;
        }

        // Select the correct story/dungeon/Wanted team before the battle freezes it.
        var enteringMembers = CurrentTeamMembers().ToArray();
        if (Battles.Current is null) ReconcileTemporaryTeam();
        var before = Wanted.ToResource();
        var wasActive = Battles.Current is not null;

        var result = Battles.Enter(new BattleSession(type, fieldId, instanceId, monsterFrom, Started: false, Paused: false) {
            Uid = Guid.Next(), RandomSeed = (uint)Random.Shared.Next(1, int.MaxValue), PlayId = playId
        });
        if (result == 0 && !wasActive)
        {
            _battleTrustMembers = CurrentTeamMembers().ToArray();
            _battleReportDamage = [];
            _battleParticipants.Clear();
            _battleParticipants.UnionWith(enteringMembers);
            _battleParticipants.UnionWith(_battleTrustMembers);
        }

        if (result == 0 && !wasActive && type == EBattleType.EnmBattleTypeWanted)
        {
            Wanted.OnBattleStarted();
            Gameplay.Publish(new WantedResourcesChanged(before));
        }
        return result;
    }

    public int StartBattle(CSStartBattle request)
    {
        using var operationTime = BeginOperation();

        if (Battles.Current is not { } battle || battle.Uid != request.BattleUid)
            return (int)EnmTextCode.EnmTextBattleVerifyBattleUidMismatch;
        if (!BattleData.Matches(request.BattleKey, request.BattleType, battle.PlayId)
            && !BattleData.IsPhasedField(request.BattleKey, request.BattleType, battle.PlayId))
        {
            Log.Flag("battle start refused for type {BattleType} field {BattleFieldId}: no data issued for key {BattleKey}",
                request.BattleType, request.BattleFieldId, request.BattleKey);
            return (int)EnmTextCode.EnmTextBattleDataNotExist;
        }

        ReconcileTemporaryTeam();
        var result = BattleContextMatches(request.BattleType, request.BattleFieldId, "start") ?
            Battles.Start(request.BattleType, request.BattleFieldId, request.BattleKey) :
            (int)EnmTextCode.EnmTextBattleStateNotMatch;
        if (result == 0)
        {
            _battleTrustMembers = CurrentTeamMembers().ToArray();
            if (!battle.Started && assets.Unlocks.ArgEvents(GlobalEventSub.StartBattleField, battle.BattleFieldId) is { Count: > 0 } rules)
                RecordProgress(rules, 1);
        }
        return result;
    }

    public int PauseBattle(EBattleType type, uint fieldId, bool paused)
    {
        using var operationTime = BeginOperation();

        return BattleContextMatches(type, fieldId, "pause") ?
            Battles.Pause(type, fieldId, paused) :
            (int)EnmTextCode.EnmTextBattleStateNotMatch;
    }

    /// <summary>Whether the battle fits the wanted run or dungeon in progress. A refusal is logged: the client
    /// does not report it and can stay stuck in the fight.</summary>
    private bool BattleContextMatches(EBattleType type, uint fieldId, string request)
    {
        var refusal = BattleContextRefusal(type, fieldId);

        if (refusal is not null)
            Log.Flag("battle {Request} refused for type {BattleType} field {BattleFieldId}: {Reason}", request, type, fieldId, refusal);
        return refusal is null;
    }

    private string? BattleContextRefusal(EBattleType type, uint fieldId)
    {
        if (type == EBattleType.EnmBattleTypeAbyss) return InAbyss && Abyss.MatchesBattle(fieldId) ? null : "not the active Abyss room";
        if (InAbyss) return "Abyss room in progress";

        if (type == EBattleType.EnmBattleTypeWanted)
            return Wanted.MatchesBattle(fieldId) ? null : $"not a battle of wanted entry {Wanted.CurrentEntryId} step {Wanted.CurrentStep}";
        if (InWantedRun) return $"wanted entry {Wanted.CurrentEntryId} in progress";

        if (type is EBattleType.EnmBattleTypeRepeatDungeon or EBattleType.EnmBattleTypeWeekDungeon or EBattleType.EnmBattleTypeHorde)
            return Dungeons.Current is not { } dungeon ? "no dungeon in progress"
                : assets.Dungeons.FightsOn(dungeon.DungeonId, fieldId) ? null
                : $"not a battle of dungeon {dungeon.DungeonId}";

        // An open world dungeon names its battles by these types. The client also uses them for world fights without a dungeon.
        if (type is EBattleType.EnmBattleTypeWorldDungeon or EBattleType.EnmBattleTypeWorldBoss
            && Dungeons.Current is { } running && assets.Dungeons.FightsOn(running.DungeonId, fieldId))
            return null;

        return Dungeons.Current is { } current ? $"dungeon {current.DungeonId} in progress" : null;
    }

    private bool IsStoryBossBattle(BattleSession battle) => battle.Type == EBattleType.EnmBattleTypeBoss
        && assets.Tasks.Types.Any(type =>
            assets.Tasks.Action(type, battle.PlayId) is { } action && (ClientTaskTarget)action.TargetType == ClientTaskTarget.StartBScenarioBattle
            && uint.TryParse(action.ClientParam2, out var field) && field == battle.BattleFieldId
            && Tasks.IsProcessing(type, assets.Tasks.TaskOfStep(type, assets.Tasks.StepOfAction(type, action.Id))));

    public BattleLeaveOutcome LeaveBattle(CSLeaveBattle report)
    {
        using var operationTime = BeginOperation();
        // The client starts a battle before its field is loaded, so the start can carry key 0
        // and only the leave names the issued data.
        var phasedField = Battles.Current is { } entered
            && BattleData.IsPhasedField(report.BattleKey, entered.Type, entered.PlayId);
        var deferredData = Battles.Current is { DataKey: 0 } pending && report.BattleKey != 0
            && (phasedField || BattleData.Matches(report.BattleKey, pending.Type, pending.PlayId));

        // Patrol encounters enter without battle_inst_id/monster_from_type but report them on leave,
        // so only identifiers sent at entry are checked.
        if (!Enum.IsDefined(report.BattleResult)
            || !Enum.IsDefined(report.MonsterFromType)
            || report.BattleType == EBattleType.EnmBattleTypePatrol
            && report.MonsterFromType == EnmMonsterFromType.EmonsterFromTable
            && !assets.Patrols.MatchesBattle(report.BattleInstId, report.BattleFieldId)
            || Battles.Current is { } running
            && (running.Uid != report.BattleUid || running.PlayId != report.BattlePlayId
                || running.DataKey != report.BattleKey && !deferredData
                || !(phasedField ? report.AntiCheatData.Count == 0 : BattleData.EchoMatches(report.BattleKey, report.AntiCheatData))
                || !ValidBattleBlackboard(report.BattleType, report.BlackboardGroup)
                || report.BlackboardGroup == 0 && report.BlackboardChars.Count != 0
                || running.BattleInstId != 0 && running.BattleInstId != report.BattleInstId
                || running.MonsterFrom != default && running.MonsterFrom != report.MonsterFromType))
        {
            Log.Flag(
                "battle leave refused for type {BattleType} field {BattleFieldId} instance {BattleInstId} source {MonsterFrom} result {Result}",
                report.BattleType, report.BattleFieldId, report.BattleInstId, report.MonsterFromType, report.BattleResult);

            return new BattleLeaveOutcome((int)EnmTextCode.EnmTextBattleStateNotMatch, RewardDelivery.Empty, false,
                RewardDelivery.Empty, []);
        }
        var blackboard = report.BlackboardGroup == 0 ? null : BlackboardContext(report.BlackboardGroup);

        if (blackboard is not null && Blackboards.CheckUpdate(blackboard, report.BlackboardChars) != 0)
            return new BattleLeaveOutcome((int)EnmTextCode.EnmTextWrongParam, RewardDelivery.Empty, false, RewardDelivery.Empty, []);

        // Bind the issued key only after validating the report. A story boss scenario can also skip the start.
        if (deferredData)
        {
            var startsOnLeave = IsStoryBossBattle(Battles.Current!);
            var code = Battles.BindDataKey(report.BattleType, report.BattleFieldId, report.BattleKey);
            if (code == 0 && startsOnLeave) code = Battles.Start(report.BattleType, report.BattleFieldId, report.BattleKey);
            if (code != 0)
                return new BattleLeaveOutcome(code, RewardDelivery.Empty, false, RewardDelivery.Empty, []);
            if (startsOnLeave) _battleTrustMembers = CurrentTeamMembers().ToArray();
        }

        // The client can skip the start when a lost hotel battle is retried. The report is validated by now,
        // so the battle starts here, else a win would not complete the step.
        if (Battles.Current is { Started: false, Type: EBattleType.EnmBattleTypeWanted }
            && BattleContextMatches(report.BattleType, report.BattleFieldId, "leave"))
        {
            var code = Battles.Start(report.BattleType, report.BattleFieldId, report.BattleKey);
            if (code != 0)
                return new BattleLeaveOutcome(code, RewardDelivery.Empty, false, RewardDelivery.Empty, []);
            _battleTrustMembers = CurrentTeamMembers().ToArray();
        }

        var settlement = Battles.Leave(report.BattleType, report.BattleFieldId,
            report.BattleResult == EBattleResultType.EnmBattleResultTypeSuccess);

        if (!settlement.Accepted || !settlement.Begun)
        {
            if (settlement.Accepted) ReconcileTemporaryTeam();

            return new BattleLeaveOutcome(settlement.Result, RewardDelivery.Empty, WantedStepCompleted: false,
                RewardDelivery.Empty, []);
        }

        RetainBattleReportContext(report.BattleUid);
        if (blackboard is not null) Blackboards.Apply(blackboard, report.BlackboardChars);
        var exposeError = settlement.Victory && report.BattleType == EBattleType.EnmBattleTypeExpose ? CheckExposeBattleLimits(report) : null;
        var rewardsAllowed = settlement.Victory && exposeError is null;
        if (report.BattleType == EBattleType.EnmBattleTypeAbyss) Abyss.RecordBattle(report.BattleFieldId, settlement.Victory);

        // Ignore client vitals of -1, which mean untracked.
        var changed = new List<ulong>();

        // A lost hotel battle is offered for retry, wiped or timed out, and the whole team comes back at full HP
        // (AllTeamDieRebirthRatio is 10000 in C_BattleFailed).
        var respawn = report.BattleType switch {
            EBattleType.EnmBattleTypeAbyss => false,
            EBattleType.EnmBattleTypeWanted => report.BattleResult is EBattleResultType.EnmBattleResultTypeDeadFail
                or EBattleResultType.EnmBattleResultTypeTimeoutFail,
            _ => report.BattleResult == EBattleResultType.EnmBattleResultTypeDeadFail
        };

        foreach (var character in report.CharacterData)
        {
            if (!CurrentTeamMembers().Contains(character.InstId))
                continue;

            var (hp, liquid) = (TeamCharacterHp(character.InstId), TeamCharacterLiquid(character.InstId));

            if (respawn)
                SetTeamCharacterVitals(character.InstId, hp: TeamCharacterMaxHp(character.InstId));
            else if (character.CurrentHp >= 0)
                SetTeamCharacterVitals(character.InstId, hp: character.CurrentHp);

            if (character.PermanentLiquid >= 0)
                SetTeamCharacterVitals(character.InstId, liquid: character.PermanentLiquid);

            if (TeamCharacterHp(character.InstId) != hp || TeamCharacterLiquid(character.InstId) != liquid)
                changed.Add(character.InstId);
        }

        var changedLiquid = ApplyCurrentCharacterLiquid(report.CharacterTemporaryLiquid);

        // battle_inst_id names the static patrol cluster (its TemplateID). Quest-spawned groups do not cool down.
        var notifications = new List<IMessage>();

        if (rewardsAllowed && report.BattleType == EBattleType.EnmBattleTypeExpose)
            notifications.AddRange(SettleExposeBattle(report));

        if (rewardsAllowed && report.BattleType == EBattleType.EnmBattleTypeExpose && LeaveRewardChest(report) is { } chest)
            notifications.Add(chest);

        if (settlement.Victory && report.BattleType == EBattleType.EnmBattleTypePatrol
                               && report.MonsterFromType == EnmMonsterFromType.EmonsterFromTable && report.BattleInstId != 0)
        {
            Battles.StartPatrolCooldown(report.BattleInstId, assets.Patrols.CooldownUntil(report.BattleInstId, UtcNow));
            notifications.Add(new SCPatrolMonsterNtf { MonsterId = report.BattleInstId, CdIsOk = false });

            if (UnlockCollections(assets.Collections.LockedObjects(CollectUnlockType.BattleWin, report.BattleInstId)) is { } unlocked)
                notifications.Add(unlocked);
        }

        var (buffUpdates, buffRemoved) = Buffs.BattleEnded(UtcNow);

        Dungeons.OnBattleEnded(report.BattleFieldId, settlement.Victory);

        var wantedBefore = Wanted.ToResource();
        var wantedNpcsBefore = Wanted.Npcs();

        var (stepCompleted, _, stepDrop) = settlement.Victory && report.BattleType == EBattleType.EnmBattleTypeWanted ?
            Wanted.OnBattleEnded(success: true, report) :
            (false, null, []);

        if (stepCompleted)
        {
            Gameplay.Publish(new WantedResourcesChanged(wantedBefore));
            RecordWantedRoomClear();
            NotifyWantedNpcs(wantedNpcsBefore);
        }

        if (rewardsAllowed)
            Gameplay.Publish(new BattleCompleted(report.BattleFieldId, report.BattleType, _battleTrustMembers));

        if (changed.Count > 0)
            Gameplay.Publish(new VitalsChanged(changed));

        if (changedLiquid)
            Gameplay.Publish(new LiquidChanged());

        if (buffUpdates.Count > 0 || buffRemoved.Count > 0)
            Gameplay.Publish(new BuffsChanged(
                buffUpdates.Select(data => (data, true)).ToList(), buffRemoved));

        // Local battle teardown is asynchronous. Let the client's team-switch pipeline request the restored story party.
        ExpireStoryTeam(notify: false);
        ReconcileTemporaryTeam();

        return new BattleLeaveOutcome(
            exposeError ?? settlement.Result,
            stepCompleted ? GrantRewards(stepDrop, EnmItemReason.EnmItemChangeWantedStepFinish) : RewardDelivery.Empty, stepCompleted,
            rewardsAllowed && report.BattleType != EBattleType.EnmBattleTypeWanted ?
                GrantBattleLoot(report.BattleFieldId) :
                RewardDelivery.Empty,
            notifications);
    }

    /// <summary>Victory loot of the battlefield at the current world level. Daily caps (RewardLimitID) are not applied.</summary>
    private RewardDelivery GrantBattleLoot(uint battleFieldId)
    {
        var dropId = Assets.BattleRewards.DropFor(battleFieldId, Progress.WorldLevel);
        if (dropId == 0) return RewardDelivery.Empty;

        var grants = Assets.DropTable.Roll(dropId, RandomSources.Loot);
        return grants.Count > 0 ? GrantRewards(grants, EnmItemReason.EnmItemChangeBattleEnd) : RewardDelivery.Empty;
    }

    /// <summary>Places the reward chest of an exposed monster where the fight ended. Opening it costs Intel risk value.</summary>
    private SCCollectionDataNtf? LeaveRewardChest(CSLeaveBattle report)
    {
        var template = Assets.BattleRewards.ChestFor(report.BattleFieldId, Progress.WorldLevel);
        if (template == 0 || report.BattleEndInfo is not { } end) return null;

        var at = end.Vector3 is { } center ? (center.X, center.Y, center.Z) : Map.Position;
        var chest = Collections.AddBattleChest(report.BattleUid, template, end.BlockId, at, UtcNow);
        return new SCCollectionDataNtf { NtfList = { Collections.ToOneCollectionData(chest) } };
    }

    /// <summary>Patrol clusters whose cooldown ended, announced as available again.</summary>
    private IEnumerable<IMessage> RespawnedPatrols(DateTimeOffset now) =>
        Battles.ExpirePatrolCooldowns(now).Select(cluster => new SCPatrolMonsterNtf { MonsterId = (uint)cluster, CdIsOk = true });

    public IReadOnlyList<ulong> HealRoster()
    {
        var healed = Characters.HealAll().ToList();

        if (healed.Count > 0)
            Gameplay.Publish(new VitalsChanged(healed));

        return healed;
    }

    public readonly record struct BattleLeaveOutcome(
        int Result,
        RewardDelivery WantedReward,
        bool WantedStepCompleted,
        RewardDelivery BattleReward,
        IReadOnlyList<IMessage> Notifications
    );
}
