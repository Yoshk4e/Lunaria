using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WantedEventPoolAssets
{
    private readonly Dictionary<uint, SWantedPosterEventPoolTable[]> _pools;

    public WantedEventPoolAssets(IEnumerable<SWantedPosterEventPoolTable> rows)
    {
        _pools = rows.GroupBy(row => row.PoolId).ToDictionary(group => group.Key, group => group.ToArray());

        foreach (var (id, pool) in _pools)
        {
            if (id == 0 || pool.Any(row => row.EventId == 0 || row.Weight == 0)
                        || pool.Select(row => row.EventId).Distinct().Count() != pool.Length)
                throw new ResourceException("S_WantedPosterEventPoolTable.json", $"Invalid weighted event pool {id}.");
        }
    }

    public IReadOnlyList<SWantedPosterEventPoolTable> Entries(uint pool) => _pools.GetValueOrDefault(pool) ?? [];

    public bool Contains(uint pool, uint eventId) => Entries(pool).Any(row => row.EventId == eventId);

    public uint Choose(uint pool, Random random, IEnumerable<uint>? excluded = null)
    {
        var skipped = excluded?.ToHashSet() ?? [];
        var candidates = Entries(pool).Where(row => !skipped.Contains(row.EventId)).ToArray();

        if (candidates.Length == 0)
            throw new ResourceException("S_WantedPosterEventPoolTable.json", $"Event pool {pool} has no eligible candidates.");

        var roll = random.NextInt64(candidates.Sum(row => (long)row.Weight));

        foreach (var row in candidates)
        {
            if (roll < row.Weight) return row.EventId;

            roll -= row.Weight;
        }
        throw new InvalidOperationException($"Weighted selection exhausted event pool {pool}.");
    }
}
