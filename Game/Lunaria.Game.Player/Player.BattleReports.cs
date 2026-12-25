using Lunaria.Common.Tracking;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    // Matches the client's battle-log flush timeout; settlement can precede its final uploads.
    private static readonly TimeSpan BattleReportDrainPeriod = TimeSpan.FromSeconds(10);
    private sealed record SettledBattleReport(ulong Uid, IReadOnlySet<ulong> Participants, DateTimeOffset AcceptUntil);

    [Untracked] private SettledBattleReport? _settledBattleReport;

    public bool AcceptsBattleReports(ulong uid) => CurrentBattle?.Uid == uid
        || _settledBattleReport is { } settled && settled.Uid == uid && UtcNow <= settled.AcceptUntil;

    public bool IsBattleReportParticipant(ulong uid, ulong instance) => CurrentBattle?.Uid == uid
        ? _battleParticipants.Contains(instance)
        : _settledBattleReport is { } settled && settled.Uid == uid && UtcNow <= settled.AcceptUntil
            && settled.Participants.Contains(instance);

    private void RetainBattleReportContext(ulong uid) =>
        _settledBattleReport = new(uid, _battleParticipants.ToHashSet(), UtcNow + BattleReportDrainPeriod);
}
