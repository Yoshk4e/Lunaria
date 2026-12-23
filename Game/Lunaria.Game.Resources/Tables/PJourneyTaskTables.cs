namespace Lunaria.Game.Resources.Tables;

[GameTable("P_NewbieTable.json", Root = "P_NewbieTable")]
public sealed record PNewbieTable : GlobalEventFinishRow
{
    public uint StageId { get; init; }
    public List<string> Reward { get; init; } = [];
}

[GameTable("P_NewbieStageTable.json", Root = "P_NewbieStageTable")]
public sealed record PNewbieStageTable : TableRow
{
    public uint Id { get; init; }
    public List<string> Reward { get; init; } = [];
}

public enum ActivityTaskRewardMode
{
    Grant,
    DisplayOnly
}

[GameTable("P_ActivityTaskTable.json", Root = "P_ActivityTaskTable")]
public sealed record PActivityTaskTable : GlobalEventFinishRow
{
    public uint GroupId { get; init; }
    public List<string> Reward { get; init; } = [];
    public ActivityTaskRewardMode RewardAbandon { get; init; }
}

[GameTable("P_ActivityTaskGroupTable.json", Root = "P_ActivityTaskGroupTable")]
public sealed record PActivityTaskGroupTable : TableRow
{
    public uint Id { get; init; }
    public uint ActivityId { get; init; }
    public uint UnlockTimeOffset { get; init; }
    public uint ResetDuration { get; init; }
}
