using System.Text.Json;

namespace Lunaria.Game.Resources;

public sealed record ButlerRewardEntry(uint ItemId, uint Count, uint Weight);
public sealed record ButlerRewardPool(uint DropId, IReadOnlyList<ButlerRewardEntry> Entries);
public sealed record ButlerRewardConfig(string Source, IReadOnlyList<ButlerRewardPool> Pools);

public sealed class ButlerRewardAssets
{
    private readonly Dictionary<uint, IReadOnlyList<ButlerRewardEntry>> _pools;

    public ButlerRewardAssets(string path, ItemAssets items)
    {
        var config = JsonSerializer.Deserialize<ButlerRewardConfig>(File.ReadAllText(path),
                         new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                     ?? throw new ResourceException(path, "missing butler reward configuration");
        _pools = config.Pools.ToDictionary(pool => pool.DropId, pool => pool.Entries);

        if (_pools.Any(pool =>
                pool.Value.Count == 0 || pool.Value.Any(entry => entry.Count == 0 || entry.Weight == 0 || !items.Exists(entry.ItemId))))
            throw new ResourceException(path, "invalid butler reward pool");
    }

    public bool Exists(uint drop) => _pools.ContainsKey(drop);

    public ItemGrant Roll(uint drop, Random random)
    {
        var pool = _pools[drop];
        var roll = random.NextInt64(pool.Sum(entry => (long)entry.Weight));

        foreach (var entry in pool)
        {
            if (roll < entry.Weight) return new(entry.ItemId, entry.Count);

            roll -= entry.Weight;
        }
        throw new InvalidOperationException("Butler reward pool exhausted");
    }
}
