namespace Lunaria.Game.Resources.Tables;

// DataEnumTypeConfig.ETaskAcceptCondType.
public enum TaskAcceptConditionType
{
    PlayerArrivePosition = 1,
    NpcState,
    PlayScenario,
    PlayerTeamLevel,
    PlayerTaskFinish,
    UnlockCondition,
    ServerTime
}

[GameTable("P_TaskAcceptTable.json", Root = "P_TaskAcceptTable")]
public sealed record PTaskAcceptTable : TableRow
{
    public uint Id { get; init; }
    public uint TaskType { get; init; }
    public uint TaskId { get; init; }
    public uint UnlockConditionId { get; init; }
    public List<uint> AcceptConditionIdList { get; init; } = [];
}

[GameTable("P_TaskAcceptCond.json", Root = "P_TaskAcceptCond")]
public sealed record PTaskAcceptCond : TableRow
{
    public uint Id { get; init; }
    public TaskAcceptConditionType ConditionType { get; init; }
    public List<string> ConditionParams { get; init; } = [];
}

[GameTable("P_TaskAcceptCondType.json", Root = "P_TaskAcceptCondType")]
public sealed record PTaskAcceptCondType : TableRow
{
    public uint Id { get; init; }
    public TaskAcceptConditionType ConditionType { get; init; }
    public uint ClientReport { get; init; }
    public uint NeedReset { get; init; }
}
