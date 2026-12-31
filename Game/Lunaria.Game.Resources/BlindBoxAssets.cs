using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class BlindBoxAssets
{
    private readonly Dictionary<uint, PBlindBoxTable> _activities;
    private readonly Dictionary<uint, PBlindBoxDropTable[]> _pools;
    public uint Token { get; }

    internal BlindBoxAssets(GameData data)
    {
        var constants = new ConstantTable<BlindBoxConstant>("P_BlindBoxConstTable.json",
            data.PBlindBoxConstTable.Values.ToDictionary(row => row.Key, row => row.Value));
        Token = constants.Number<uint>(BlindBoxConstant.BlindBoxMoneyId);
        _activities = data.PBlindBoxTable.Values.ToDictionary(row => row.ActivityId);

        _pools = data.PBlindBoxDropTable.Values.GroupBy(row => row.BlindBoxId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());
        if (data.Items.Get(Token) is null) throw new InvalidDataException("Unknown blind-box currency");

        foreach (var activity in _activities.Values)
        {
            if (activity.PullCount == 0 || activity.CoinCosts.Count != activity.PullCount
                                        || !_pools.TryGetValue(activity.BlindBoxId, out var pool) || pool.Length != activity.PullCount
                                        || pool.Any(row =>
                                            row.PullWeights.Count != activity.PullCount || row.ItemCount == 0 ||
                                            data.Items.Get(row.ItemId) is null))
                throw new InvalidDataException($"Invalid blind-box pool for activity {activity.ActivityId}");

            // Every possible remaining prize must be drawable on the last pull.
            if (pool.Any(row => row.PullWeights.Last() == 0)) throw new InvalidDataException("Incomplete blind-box final weights");
        }
    }

    public PBlindBoxTable? Activity(uint id) => _activities.GetValueOrDefault(id);
    public IReadOnlyList<PBlindBoxDropTable> Pool(uint activity) => _pools[_activities[activity].BlindBoxId];

    public PBlindBoxDropTable? Roll(uint activity, IReadOnlySet<uint> drawn, Random random)
    {
        var pool = Pool(activity).Where(row => !drawn.Contains(row.Id)).ToArray();
        if (pool.Length == 0) return null;

        var total = pool.Sum(row => (long)row.PullWeights[drawn.Count]);
        if (total == 0) throw new InvalidDataException($"Blind-box activity {activity} has no weighted prizes at pull {drawn.Count + 1}");

        var roll = random.NextInt64(total);

        foreach (var row in pool)
        {
            roll -= row.PullWeights[drawn.Count];
            if (roll < 0) return row;
        }
        throw new InvalidOperationException("Blind-box weight selection failed");
    }
}
