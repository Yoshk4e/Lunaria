namespace Lunaria.Game.Resources.Tables;

[GameTable("P_TalentTemplateTable.json", Root = "P_TalentTemplateTable")]
public sealed record PTalentTemplateTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint TemplateId { get; init; }
}
