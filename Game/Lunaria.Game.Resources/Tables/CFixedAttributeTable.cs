namespace Lunaria.Game.Resources.Tables;

[GameTable("C_FixedAttributeTable.json", Root = "C_FixedAttributeTable")]
public record CFixedAttributeTable : TableRow
{
    public uint Id { get; init; }
    public uint TeamId { get; init; }
    public uint PermanentLiquidMax { get; init; }
    public int MoveSpeedRatio { get; init; }
    public int ShieldEffectScale { get; init; }
}
