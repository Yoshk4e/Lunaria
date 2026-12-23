namespace Lunaria.Game.Resources.Tables;

public enum ChallengeRewardType
{
    TotalScore = 1,
    AllLevelPassed
}

[GameTable("P_ChallengeStageActivityConfig.json", Root = "P_ChallengeStageActivityConfig")]
public sealed record PChallengeStageActivityConfig : TableRow
{
    public uint Id { get; init; }
    public string SubModuleName { get; init; } = "";
    public uint ActivityId { get; init; }
    public bool SaveMinValue { get; init; }
    public bool ClientSettle { get; init; }
}

[GameTable("P_ChallengeStageActivityLevel.json", Root = "P_ChallengeStageActivityLevel")]
public sealed record PChallengeStageActivityLevel : TableRow
{
    public uint Id { get; init; }
    public uint ActivityId { get; init; }
    public uint PreLevelId { get; init; }
    public uint UnlockAfterStartDay { get; init; }
    public uint UnlockAddSeconds { get; init; }
    public List<uint> Condition1Value { get; init; } = [];
    public List<uint> Condition2Value { get; init; } = [];
    public List<uint> Condition3Value { get; init; } = [];
    public ulong TargetMapId { get; init; }
}

[GameTable("P_ChallengeStageActivityReward.json", Root = "P_ChallengeStageActivityReward")]
public sealed record PChallengeStageActivityReward : TableRow
{
    public uint Id { get; init; }
    public uint ActivityId { get; init; }
    public List<uint> LevelIdList { get; init; } = [];
    public ChallengeRewardType Type { get; init; }
    public string Param1 { get; init; } = "";
    public uint Drop { get; init; }
}
