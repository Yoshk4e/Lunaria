using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    // Matches the client's battle-log flush timeout; settlement can precede its final uploads.
    private static readonly TimeSpan BattleReportDrainPeriod = TimeSpan.FromSeconds(10);
    private sealed record SettledBattleReport(ulong Uid, IReadOnlySet<ulong> Participants, Dictionary<BattleDamageRule, ulong> Damage,
        DateTimeOffset AcceptUntil);

    [Untracked] private SettledBattleReport? _settledBattleReport;
    [Untracked] private Dictionary<BattleDamageRule, ulong> _battleReportDamage = [];

    public bool AcceptsBattleReports(ulong uid) => CurrentBattle?.Uid == uid
        || _settledBattleReport is { } settled && settled.Uid == uid && IsDraining(settled);

    public bool IsBattleReportParticipant(ulong uid, ulong instance) => CurrentBattle?.Uid == uid
        ? _battleParticipants.Contains(instance)
        : _settledBattleReport is { } settled && settled.Uid == uid && IsDraining(settled)
            && settled.Participants.Contains(instance);

    // The client holds its reports back from the map entry reply until the entry is finished.
    private bool IsDraining(SettledBattleReport settled) => Map.Phase == MapPhase.Entering || UtcNow <= settled.AcceptUntil;

    /// <summary>Records the player's team progress from a newly stored battle log segment.</summary>
    public void RecordBattleReport(CSBattleLogReport report)
    {
        using var operationTime = BeginOperation();
        RecordBattleSkillCasts(report);
        RecordBattleActions(report);
        RecordMonsterKills(report);
        RecordBattleDamage(report);
    }

    private void RecordBattleSkillCasts(CSBattleLogReport report)
    {
        var casts = report.Events.Select(entry => entry.SkillCast)
            .Where(cast => cast is not null && IsBattleReportParticipant(report.BattleUid, cast.InstId)).ToArray();
        if (casts.Length == 0) return;

        RecordCasts(GlobalEventSub.BattleCastSkill, cast => cast.SkillType);
        RecordCasts(GlobalEventSub.BattleCastSkillDaily, cast => cast.SkillType);
        RecordCasts(GlobalEventSub.BattleCastSkillId, cast => (uint)cast.SkillId);

        void RecordCasts(GlobalEventSub type, Func<PBSkillCastEvent, uint> skill)
        {
            foreach (var rule in Assets.Unlocks.EventsOfSubType(type))
                RecordProgress([rule], (ulong)casts.Count(cast => UnlockAssets.MatchesSkill(rule, (ulong)cast.CharacterId, skill(cast))));
        }
    }

    private void RecordBattleActions(CSBattleLogReport report)
    {
        RecordActions(GlobalEventSub.BattleParrySuccess, entry => entry.ParrySuccess?.InstId);
        RecordActions(GlobalEventSub.PerfectDodge, entry => entry.PerfectDodge?.InstId);
        RecordActions(GlobalEventSub.TriggerStun, entry => entry.StunTriggered?.InstId);
        RecordActions(GlobalEventSub.ElementReactionCount, entry => entry.ElementReaction?.InstId);

        void RecordActions(GlobalEventSub type, Func<PBBattleEvent, ulong?> actor)
        {
            var count = report.Events.Count(entry => actor(entry) is { } id && IsBattleReportParticipant(report.BattleUid, id));
            if (count > 0)
                RecordProgress(Assets.Unlocks.CountEvents(type), (ulong)count);
        }
    }

    private void RecordMonsterKills(CSBattleLogReport report)
    {
        var kills = report.Events.Select(entry => entry.PawnDeath).OfType<PBPawnDeathEvent>()
            .Where(death => death is { InstId: > 0, CharacterId: > 0 }
                            && !IsBattleReportParticipant(report.BattleUid, death.InstId)
                            && IsBattleReportParticipant(report.BattleUid, death.KillerInstId))
            .Select(death => (ulong)death.CharacterId).ToArray();
        if (kills.Length == 0) return;

        foreach (var rule in Assets.Unlocks.EventsOfSubType(GlobalEventSub.CharacterMonsterKillTotal))
        {
            var monsters = UnlockAssets.NumericArgs(rule.Args);
            RecordProgress([rule], (ulong)kills.Count(monsters.Contains));
        }
    }

    private void RecordBattleDamage(CSBattleLogReport report)
    {
        var hits = report.Events.Select(entry => entry.AttackHit).OfType<PBAttackHitEvent>()
            .Where(hit => hit.DamageValue > 0 && IsBattleReportParticipant(report.BattleUid, hit.InstId)
                         && hit.TargetInstIds.Any(target => target > 0 && !IsBattleReportParticipant(report.BattleUid, target)))
            .ToArray();
        if (hits.Length == 0) return;

        var battleDamage = _settledBattleReport is { } settled && settled.Uid == report.BattleUid ? settled.Damage : _battleReportDamage;
        var reached = new List<EventRequirement>();
        foreach (var rule in assets.Unlocks.BattleDamageRules)
        {
            var damage = hits.Where(hit => rule.MatchesCharacter(hit.CharacterId))
                .Aggregate(UInt128.Zero, (total, hit) => total + hit.DamageValue);
            if (damage == 0) continue;

            if (rule.BattleThreshold is not { } threshold)
            {
                GlobalEvents.Record(rule.Event.SubType, rule.Event.Args, ulong.CreateSaturating(damage));
                continue;
            }

            var before = battleDamage.GetValueOrDefault(rule);
            var after = ulong.CreateSaturating(before + damage);
            battleDamage[rule] = after;
            if (before / BattleDamageRule.UnitsPerPoint < threshold && after / BattleDamageRule.UnitsPerPoint >= threshold)
                reached.Add(rule.Event);
        }

        if (reached.Count > 0) RecordProgress(reached, 1);
        else RefreshGlobalUnlocks();
    }

    /// <summary>Restarts the drain period once the map entry that paused the client's uploads is finished.</summary>
    public void ResumeBattleReportDrain()
    {
        if (_settledBattleReport is { } settled)
            _settledBattleReport = settled with { AcceptUntil = UtcNow + BattleReportDrainPeriod };
    }

    private void RetainBattleReportContext(ulong uid) =>
        _settledBattleReport = new(uid, _battleParticipants.ToHashSet(), _battleReportDamage, UtcNow + BattleReportDrainPeriod);
}
