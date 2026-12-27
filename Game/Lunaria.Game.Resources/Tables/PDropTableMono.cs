namespace Lunaria.Game.Resources.Tables;

[GameTable("P_DropTable_Mono.json", Root = "P_DropTable_Mono")]
public sealed record PDropTableMono : TableRow
{
    public uint Id { get; init; }
    public List<uint> SubDrops { get; init; } = [];
    public List<uint> DropGroupId { get; init; } = [];
    public List<string> FixedDrop { get; init; } = [];
}
