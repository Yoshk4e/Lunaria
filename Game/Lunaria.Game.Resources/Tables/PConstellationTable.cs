namespace Lunaria.Game.Resources.Tables;

[GameTable("P_ConstellationTable.json", Root = "P_ConstellationTable")]
public sealed record PConstellationTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint Point { get; init; }
    public List<string> AttributeType { get; init; } = [];
    public List<int> AttributeValue { get; init; } = [];
}
