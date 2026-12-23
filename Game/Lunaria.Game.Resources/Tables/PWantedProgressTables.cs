namespace Lunaria.Game.Resources.Tables;

[GameTable("P_WPTalentTable.json", Root = "P_WPTalentTable")]
public record PWPTalentTable : TableRow
{
    public uint Id { get; init; }
    public uint NeedEntryId { get; init; }
    public uint ItemId { get; init; }
}

public enum WantedPrerequisite : uint
{
    Any,
    All
}

[GameTable("P_WPTalentNodeTable.json", Root = "P_WPTalentNodeTable")]
public record PWPTalentNodeTable : TableRow
{
    public uint Id { get; init; }
    public uint TreeId { get; init; }
    public WantedPrerequisite PreType { get; init; }
    public List<uint> PreId { get; init; } = [];
    public uint NodeConsume { get; init; }
    public List<uint> NodeEffects { get; init; } = [];
}

[GameTable("P_WPCreditTable.json", Root = "P_WPCreditTable")]
public record PWPCreditTable : TableRow
{
    public uint Id { get; init; }
    public uint WorldLevel { get; init; }
    public uint CreditMaxWeek { get; init; }
}

[GameTable("P_WPCreditAwardTable.json", Root = "P_WPCreditAwardTable")]
public record PWPCreditAwardTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint Target { get; init; }
    public List<string> Award { get; init; } = [];
}
