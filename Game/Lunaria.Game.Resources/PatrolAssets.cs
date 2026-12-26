using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class PatrolAssets
{
    // OnMonsterDataResponse divides both vectors by 100 before setting the cluster transform.
    private const int CoordinateScale = 100;
    private const string TableFile = "P_PatrolMonsterClusterTable.json";
    private readonly FrozenDictionary<long, MonsterPos[]> _byBlock;
    private readonly FrozenDictionary<long, PPatrolMonsterClusterTable> _clusters;
    private readonly FrozenDictionary<uint, PRefreshTable> _refreshes;

    public PatrolAssets(IEnumerable<PPatrolMonsterClusterTable> rows, IEnumerable<PRefreshTable> refreshes)
    {
        _clusters = rows.ToFrozenDictionary(row => row.Id);
        _refreshes = refreshes.ToFrozenDictionary(row => row.Id);
        foreach (var row in _clusters.Values)
        {
            if (row.Id < 0 || row.Id > uint.MaxValue)
                throw new ResourceException(TableFile, $"cluster {row.Id} cannot be represented in patrol cooldown messages");
            if (!_refreshes.TryGetValue(row.RefreshConfigId, out var refresh))
                throw new ResourceException(TableFile, $"cluster {row.Id} references missing refresh {row.RefreshConfigId}");
            if (refresh.RefreshType is not (RefreshPeriod.Never or RefreshPeriod.Daily))
                throw new ResourceException("P_RefreshTable.json", $"unsupported patrol refresh type {refresh.RefreshType} for {refresh.Id}");
        }
        _byBlock = _clusters.Values.GroupBy(row => row.BlockId).ToFrozenDictionary(group => group.Key,
            group => group.OrderBy(row => row.Id).Select(ToMonsterPosition).ToArray());
    }

    public bool MatchesBattle(long clusterId, uint battleFieldId) => clusterId != 0
        && _clusters.TryGetValue(clusterId, out var row)
        && (row.BattleFieldId == 0 || row.BattleFieldId == battleFieldId);

    public DateTimeOffset CooldownUntil(long clusterId, DateTimeOffset defeatedAt) =>
        _refreshes[_clusters[clusterId].RefreshConfigId].RefreshType == RefreshPeriod.Daily
            ? GameDay.Start(defeatedAt).AddDays(1)
            : DateTimeOffset.MaxValue;

    public IEnumerable<MonsterPos> Positions(IEnumerable<long> blockIds) => blockIds.Distinct().Order()
        .Where(_byBlock.ContainsKey).SelectMany(id => _byBlock[id]).Select(position => position.Clone());

    private static MonsterPos ToMonsterPosition(PPatrolMonsterClusterTable row)
    {
        var position = FVectorText.Parse(row.Position, TableFile, CoordinateScale);
        var rotation = FVectorText.Parse(row.Rotation, TableFile, CoordinateScale);
        return new MonsterPos {
            Id = row.Id,
            Pos = new Vector3Int { X = position.X, Y = position.Y, Z = position.Z },
            Rot = new Vector3Int { X = rotation.X, Y = rotation.Y, Z = rotation.Z }
        };
    }
}
