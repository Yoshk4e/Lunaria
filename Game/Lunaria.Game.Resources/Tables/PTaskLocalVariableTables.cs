namespace Lunaria.Game.Resources.Tables;

public abstract record PTaskLocalVariable : TableRow
{
    public uint Id { get; init; }
    public uint TaskType { get; init; }
    public uint TaskId { get; init; }
    public long VarValue { get; init; }
    public string VarName { get; init; } = "";
}

[GameTable("P_TaskLocalVar_QuestMain.json", Root = "P_TaskLocalVar_QuestMain")]
public sealed record PTaskLocalVarQuestMain : PTaskLocalVariable;

[GameTable("P_TaskLocalVar_POIQuest.json", Root = "P_TaskLocalVar_POIQuest")]
public sealed record PTaskLocalVarPOIQuest : PTaskLocalVariable;

[GameTable("P_TaskLocalVar_Wanted.json", Root = "P_TaskLocalVar_Wanted")]
public sealed record PTaskLocalVarWanted : PTaskLocalVariable;

[GameTable("P_TaskLocalVar_DailyTask.json", Root = "P_TaskLocalVar_DailyTask")]
public sealed record PTaskLocalVarDailyTask : PTaskLocalVariable;
