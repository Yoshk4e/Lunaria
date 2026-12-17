namespace Lunaria.Game.Resources.Tables;

[GameTable("P_BagTable.json", Root = "P_BagTable")]
public sealed record PBagTable : TableRow
{
    public uint Id { get; init; }
    public uint MaxCell { get; init; }
    public BagType BagType { get; init; }
    public uint BagFilterType { get; init; }
}
