namespace Lunaria.Game.Resources.Tables;

public record GlobalEventFinishRow : TableRow
{
    public uint Id { get; init; }
    public GlobalEventSub SubType { get; init; }
    public ulong NeedCount { get; init; }
    public List<string> Args { get; init; } = [];
    public uint RecordType { get; init; }
}

[GameTable("P_GlobalEventFinish_Unlock.json", Root = "P_GlobalEventFinish_Unlock")]
public sealed record PGlobalEventFinishUnlock : GlobalEventFinishRow;

[GameTable("P_GlobalEventFinish_Newbie.json", Root = "P_GlobalEventFinish_Newbie")]
public sealed record PGlobalEventFinishNewbie : GlobalEventFinishRow;

[GameTable("P_GlobalEventFinish_DailyMisson.json", Root = "P_GlobalEventFinish_DailyMisson")]
public sealed record PGlobalEventFinishDailyMisson : GlobalEventFinishRow;

[GameTable("P_GlobalEventFinish_Achievement.json", Root = "P_GlobalEventFinish_Achievement")]
public sealed record PGlobalEventFinishAchievement : GlobalEventFinishRow;

[GameTable("P_GlobalEventTable.json", Root = "P_GlobalEventTable")]
public sealed record PGlobalEventTable : TableRow
{
    public uint Id { get; init; }
    public GlobalEventSub SubType { get; init; }
    public bool ClientJudge { get; init; }
}
