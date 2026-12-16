namespace Lunaria.Game.Resources.Tables;

[GameTable("P_TalentSkillContentTable.json", Root = "P_TalentSkillContentTable")]
public sealed record PTalentSkillContentTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint NodeId { get; init; }
    public uint SkillId { get; init; }
    public uint Level { get; init; }
    public List<uint> ItemIdList { get; init; } = [];
    public List<uint> ItemCountList { get; init; } = [];
    public uint MoneyCount { get; init; }
    public uint BreakLevel { get; init; }
}
