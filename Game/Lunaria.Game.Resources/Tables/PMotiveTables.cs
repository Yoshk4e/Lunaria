namespace Lunaria.Game.Resources.Tables;

[GameTable("P_MotiveBreakLimitTable.json", Root = "P_MotiveBreakLimitTable")]
public sealed record PMotiveBreakLimitTable : TableRow
{
    public uint Id { get; init; }
    public uint BreakLevel { get; init; }
    public uint NeedWorldLevel { get; init; }
}

[GameTable("P_MotiveRefineTemplateTable.json", Root = "P_MotiveRefineTemplateTable")]
public sealed record PMotiveRefineTemplateTable : TableRow
{
    public uint Id { get; init; }
    public uint TemplateId { get; init; }
    public uint RefineLevel { get; init; }
    public uint SubAttributeScale { get; init; }
}

[GameTable("P_MotiveConstConfig.json", Root = "P_MotiveConstConfig")]
public sealed record PMotiveConstConfig : TableRow
{
    public uint Id { get; init; }
    public string Key { get; init; } = "";
    public string Value { get; init; } = "";
}

[GameTable("P_MotiveSkinTable.json", Root = "P_MotiveSkinTable")]
public sealed record PMotiveSkinTable : TableRow
{
    public uint Id { get; init; }
    public uint MotiveId { get; init; }
}

[GameTable("P_DecomposeMotiveTable.json", Root = "P_DecomposeMotiveTable")]
public sealed record PDecomposeMotiveTable : TableRow
{
    public uint Id { get; init; }
    public List<string> Items { get; init; } = [];
}

[GameTable("P_DecomposeConstTable.json", Root = "P_DecomposeConstTable")]
public sealed record PDecomposeConstTable : TableRow
{
    public uint Id { get; init; }
    public string Key { get; init; } = "";
    public string Value { get; init; } = "";
}
