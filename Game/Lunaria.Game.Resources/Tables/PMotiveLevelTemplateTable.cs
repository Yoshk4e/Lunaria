namespace Lunaria.Game.Resources.Tables;

[GameTable("P_MotiveLevelTemplateTable.json", Root = "P_MotiveLevelTemplateTable")]
public record PMotiveLevelTemplateTable : TableRow
{
    public uint Id { get; init; }
    public uint BreakLevel { get; init; }
    public uint Level { get; init; }
    public uint ScaleMaxhp { get; init; }
    public uint ScaleAtk { get; init; }
}
