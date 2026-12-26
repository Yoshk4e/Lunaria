namespace Lunaria.Game.Resources.Tables;

[GameTable("P_FunctionalNPCTable.json", Root = "P_FunctionalNPCTable")]
public record PFunctionalNPCTable : TableRow
{
    public ulong Id { get; init; }
    public ulong MapId { get; init; }
    public string Position { get; init; } = "";
    public string Rotation { get; init; } = "";

    public uint Type { get; init; }

    public ulong TemplateId { get; init; }
    public uint NpcInfoId { get; init; }
}

[GameTable("P_FunctionalNPCTable_Main.json", Root = "P_FunctionalNPCTable_Main")]
public sealed record PFunctionalNPCTableMain : PFunctionalNPCTable;

[GameTable("P_FunctionalNPCTable_QD.json", Root = "P_FunctionalNPCTable_QD")]
public sealed record PFunctionalNPCTableQD : PFunctionalNPCTable;

[GameTable("P_FunctionalNPC_Com.json", Root = "P_FunctionalNPC_Com")]
public sealed record PFunctionalNPCCom : PFunctionalNPCTable;

[GameTable("P_FunctionalNPC_Com_QD.json", Root = "P_FunctionalNPC_Com_QD")]
public sealed record PFunctionalNPCComQD : PFunctionalNPCTable;
