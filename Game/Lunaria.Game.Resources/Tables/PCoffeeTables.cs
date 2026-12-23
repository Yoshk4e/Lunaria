namespace Lunaria.Game.Resources.Tables;

public enum CoffeeGameMode
{
    Normal = 1,
    Endless = 2
}

public enum CoffeeStar : uint
{
    Score = 1,
    Time = 2,
    Combo = 3
}

public enum CoffeeStageStatus : uint
{
    Locked,
    Unlocked,
    Cleared
}

public abstract record CoffeeUnlockRow : TableRow
{
    public uint Id { get; init; }
    public GlobalEventSub SubType { get; init; }
    public ulong NeedCount { get; init; }
    public List<string> Args { get; init; } = [];
}

[GameTable("P_CoffeeStage.json", Root = "P_CoffeeStage")]
public sealed record PCoffeeStage : CoffeeUnlockRow
{
    public CoffeeGameMode CoffeeGameMode { get; init; }
    public List<string> RankRewardS { get; init; } = [];
    public List<string> RankRewardA { get; init; } = [];
    public List<string> RankRewardB { get; init; } = [];
    public List<string> ReplayReward { get; init; } = [];
    public uint ReplayRiskCost { get; init; }
    public List<string> ScoreRewardNum { get; init; } = [];
    public uint Condition1Value { get; init; }
    public uint Condition2Value { get; init; }
    public uint Condition3Value { get; init; }
}

[GameTable("P_CoffeeIngre.json", Root = "P_CoffeeIngre")]
public sealed record PCoffeeIngre : CoffeeUnlockRow;

[GameTable("P_CoffeeAddIns.json", Root = "P_CoffeeAddIns")]
public sealed record PCoffeeAddIns : CoffeeUnlockRow;
