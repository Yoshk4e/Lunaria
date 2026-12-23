namespace Lunaria.Game.Resources.Tables;

[GameTable("C_OutsideAttributeSourceTable.json", Root = "C_OutsideAttributeSourceTable")]
public sealed record COutsideAttributeSourceTable : TableRow
{
    public OutsideAttributeSource Id { get; init; }
    public ulong Prefix { get; init; }
    public uint Order { get; init; }
}
