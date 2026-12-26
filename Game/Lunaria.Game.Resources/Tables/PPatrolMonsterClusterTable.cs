namespace Lunaria.Game.Resources.Tables;

[GameTable("P_PatrolMonsterClusterTable.json", Root = "P_PatrolMonsterClusterTable")]
public sealed record PPatrolMonsterClusterTable : TableRow
{
    public long Id { get; init; }
    public long BlockId { get; init; }
    public uint BattleFieldId { get; init; }
    public uint RefreshConfigId { get; init; }
    public string Position { get; init; } = "";
    public string Rotation { get; init; } = "";
}
