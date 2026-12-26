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

    public PatrolAssets(IEnumerable<PPatrolMonsterClusterTable> rows)
    {
        _byBlock = rows.GroupBy(row => row.BlockId).ToFrozenDictionary(group => group.Key,
            group => group.OrderBy(row => row.Id).Select(ToMonsterPosition).ToArray());
    }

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
