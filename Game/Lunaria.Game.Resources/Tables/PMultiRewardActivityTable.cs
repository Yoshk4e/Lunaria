namespace Lunaria.Game.Resources.Tables;

public enum MultiRewardGameplay
{
    Dungeon = 1,
    Wanted = 2
}

public enum MultiRewardReset
{
    Daily = 1,
    Weekly = 2,
    Activity = 3
}

[GameTable("P_MultiRewardActivityTable.json", Root = "P_MultiRewardActivityTable")]
public sealed record PMultiRewardActivityTable : TableRow
{
    public uint Id { get; init; }
    public MultiRewardGameplay Type { get; init; }
    public List<uint> Param { get; init; } = [];
    public MultiRewardReset CountType { get; init; }
    public uint Count { get; init; }
    public uint Factor { get; init; }
}
