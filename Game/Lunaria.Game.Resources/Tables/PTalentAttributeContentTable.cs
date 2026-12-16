namespace Lunaria.Game.Resources.Tables;

[GameTable("P_TalentAttributeContentTable.json", Root = "P_TalentAttributeContentTable")]
public sealed record PTalentAttributeContentTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint NodeId { get; init; }
    public string AttributeType { get; init; } = "";
    public uint AttributeValue { get; init; }
    public List<uint> ItemIdList { get; init; } = [];
    public List<uint> ItemCountList { get; init; } = [];
    public uint MoneyCount { get; init; }
}
