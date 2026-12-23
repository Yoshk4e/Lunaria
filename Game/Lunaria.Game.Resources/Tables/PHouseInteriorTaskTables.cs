namespace Lunaria.Game.Resources.Tables;

[GameTable("P_HouseInteriorTaskTable.json", Root = "P_HouseInteriorTaskTable")]
public sealed record PHouseInteriorTaskTable : TableRow
{
    public uint Id { get; init; }
    public GlobalEventSub SubType { get; init; }
    public ulong NeedCount { get; init; }
    public List<string> Args { get; init; } = [];
    public uint ChapterId { get; init; }
    public List<string> RewardList { get; init; } = [];
}

[GameTable("P_HouseInteriorChapterTable.json", Root = "P_HouseInteriorChapterTable")]
public sealed record PHouseInteriorChapterTable : TableRow
{
    public uint Id { get; init; }
    public uint ChapterId { get; init; }
    public uint FinishTaskCount { get; init; }
    public List<string> RewardList { get; init; } = [];
}
