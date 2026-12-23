namespace Lunaria.Game.Resources.Tables;

[GameTable("P_ItemEffectTypeTable.json", Root = "P_ItemEffectTypeTable")]
public record PItemEffectTypeTable : TableRow
{
    public uint Id { get; init; }
    public int Revive { get; init; }
    public ItemEffectKind EffectType { get; init; }
    public int Cd { get; init; }
}
