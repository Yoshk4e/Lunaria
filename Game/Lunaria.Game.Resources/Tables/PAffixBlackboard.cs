namespace Lunaria.Game.Resources.Tables;

public enum BlackboardType
{
    ClientReadAndWrite = 1,
    ClientOnlyRead,
    WantedCoinCnt,
    WPGemTagCnt,
    WPBlessLeagueCnt
}

[GameTable("P_AffixBlackboard.json", Root = "P_AffixBlackboard")]
public sealed record PAffixBlackboard : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public string Key { get; init; } = "";
    public BlackboardType Type { get; init; }
    public List<uint> Params { get; init; } = [];
    public float InitValue { get; init; }
}
