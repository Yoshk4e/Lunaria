namespace Lunaria.Game.Dungeons;

public sealed record DungeonRun(
    ulong DungeonId,
    uint BattleId,
    ulong PlayId,
    uint SelectDropId,
    uint ContinuousTimes,
    uint StaminaPaid,
    uint LastCompletedBattle = 0
)
{
    public bool TrainingSettled { get; init; }
}

public sealed record DungeonRewardSelection(ulong DungeonId, uint SelectDropId, uint ContinuousTimes);
public sealed record DungeonPendingReward(ulong DungeonId, uint SelectDropId, uint ContinuousTimes, DateTimeOffset ExpiresAt);
