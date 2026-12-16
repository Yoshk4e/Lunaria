namespace Lunaria.Game.Resources.Tables;

[GameTable("C_BattleAttributeTable.json", Root = "C_BattleAttributeTable")]
public sealed record CBattleAttributeTable : TableRow
{
    public uint Id { get; init; }
    public ClientAttribute AttrEnum { get; init; }
    public bool AllowPermyriad { get; init; }
}
