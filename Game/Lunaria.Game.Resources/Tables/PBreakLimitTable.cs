namespace Lunaria.Game.Resources.Tables;

[GameTable("P_BreakLimitTable.json", Root = "P_BreakLimitTable")]
public sealed record PBreakLimitTable : TableRow
{
    public uint Id { get; init; }
    public uint BreakLevel { get; init; }
    public uint NeedWorldLevel { get; init; }
}
