using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    // Matches the client's battle-log flush timeout; settlement can precede its final uploads.
    private static readonly TimeSpan BattleReportDrainPeriod = TimeSpan.FromSeconds(10);
    private sealed record SettledBattleReport(ulong Uid, IReadOnlySet<ulong> Participants, DateTimeOffset AcceptUntil);

    [Untracked] private SettledBattleReport? _settledBattleReport;

    public bool AcceptsBattleReports(ulong uid) => CurrentBattle?.Uid == uid
        || _settledBattleReport is { } settled && settled.Uid == uid && IsDraining(settled);

    public bool IsBattleReportParticipant(ulong uid, ulong instance) => CurrentBattle?.Uid == uid
        ? _battleParticipants.Contains(instance)
        : _settledBattleReport is { } settled && settled.Uid == uid && IsDraining(settled)
            && settled.Participants.Contains(instance);

    // The client holds its reports back from the map entry reply until the entry is finished.
    private bool IsDraining(SettledBattleReport settled) => Map.Phase == MapPhase.Entering || UtcNow <= settled.AcceptUntil;

    /// <summary>Counts the skills the player's own team cast in a newly stored battle log segment.</summary>
    public void RecordBattleReport(CSBattleLogReport report)
    {
        using var operationTime = BeginOperation();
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

    /// <summary>Restarts the drain period once the map entry that paused the client's uploads is finished.</summary>
    public void ResumeBattleReportDrain()
    {
        if (_settledBattleReport is { } settled)
            _settledBattleReport = settled with { AcceptUntil = UtcNow + BattleReportDrainPeriod };
    }

    private void RetainBattleReportContext(ulong uid) =>
        _settledBattleReport = new(uid, _battleParticipants.ToHashSet(), UtcNow + BattleReportDrainPeriod);
}
