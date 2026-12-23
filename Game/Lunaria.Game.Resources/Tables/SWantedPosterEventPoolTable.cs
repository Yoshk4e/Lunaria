namespace Lunaria.Game.Resources.Tables;

[GameTable("S_WantedPosterEventPoolTable.json", Root = "S_WantedPosterEventPoolTable")]
public sealed record SWantedPosterEventPoolTable : TableRow
{
    public uint Id { get; init; }
    public uint PoolId { get; init; }
    public uint EventId { get; init; }
    public uint Weight { get; init; }
}
