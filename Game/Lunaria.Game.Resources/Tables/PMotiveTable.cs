namespace Lunaria.Game.Resources.Tables;

[GameTable("P_MotiveTable.json", Root = "P_MotiveTable")]
public record PMotiveTable : TableRow
{
    public uint Id { get; init; }
    public uint Rare { get; init; }
    public uint Identity { get; init; }
    public MotiveType MotiveType { get; init; }
    public int Maxhp { get; init; }
    public int Atk { get; init; }
    public List<string> SubAttributeType { get; init; } = [];
    public List<int> SubAttributeValue { get; init; } = [];
    public uint BreakTemplateId { get; init; }
    public uint RefineTemplateId { get; init; }
    public uint BreakSkinId { get; init; }
}
