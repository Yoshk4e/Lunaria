namespace Lunaria.Game.Resources.Tables;

[GameTable("C_WorldData.json", Root = "C_WorldData")]
public sealed record CWorldData : TableRow
{
    public ulong Id { get; init; }
    public ulong BelongWorldId { get; init; }
}
