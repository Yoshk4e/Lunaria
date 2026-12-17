namespace Lunaria.Game.Resources.Tables;

[GameTable("P_DropTable_System.json", Root = "P_DropTable_System")]
public sealed record PDropTableSystem : TableRow
{
    public uint Id { get; init; }
    public List<uint> SubDrops { get; init; } = [];
    public List<uint> DropGroupId { get; init; } = [];
    public List<string> FixedDrop { get; init; } = [];
    public uint ShowType { get; init; }
    public List<string> RewardShow { get; init; } = [];
}
