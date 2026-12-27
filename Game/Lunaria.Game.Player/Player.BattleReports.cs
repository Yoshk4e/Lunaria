using Lunaria.Common.Tracking;
using Lunaria.Game.World;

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

    /// <summary>Restarts the drain period once the map entry that paused the client's uploads is finished.</summary>
    public void ResumeBattleReportDrain()
    {
        if (_settledBattleReport is { } settled)
            _settledBattleReport = settled with { AcceptUntil = UtcNow + BattleReportDrainPeriod };
    }

    private void RetainBattleReportContext(ulong uid) =>
        _settledBattleReport = new(uid, _battleParticipants.ToHashSet(), UtcNow + BattleReportDrainPeriod);
}
