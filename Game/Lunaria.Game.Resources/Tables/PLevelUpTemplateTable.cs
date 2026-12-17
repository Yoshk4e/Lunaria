namespace Lunaria.Game.Resources.Tables;

[GameTable("P_LevelUpTemplateTable.json", Root = "P_LevelUpTemplateTable")]
public record PLevelUpTemplateTable : TableRow
{
    public uint Id { get; init; }
    public uint BreakLevel { get; init; }
    public uint Level { get; init; }
    public uint ScaleMaxhp { get; init; }
    public uint ScaleAtk { get; init; }
    public uint ScaleDef { get; init; }
}
