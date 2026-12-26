namespace Lunaria.Game.Resources.Tables;

[GameTable("P_LevelUpCostTable.json", Root = "P_LevelUpCostTable")]
public record PLevelUpCostTable : TableRow
{
    public uint Id { get; init; }
    public uint Rare { get; init; }
    public uint Level { get; init; }
    public uint MaxExp { get; init; }
    public uint Money { get; init; }
}
