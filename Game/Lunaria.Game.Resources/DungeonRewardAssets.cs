using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class DungeonRewardAssets
{
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _fixed = [];
    private readonly DropTableAssets _random;
    private readonly ImplementDropAssets _implements;

    public DungeonRewardAssets(
        IEnumerable<PDropTableSystem> system,
        IReadOnlyDictionary<string, SDungeonDropTable> rows,
        ItemAssets items,
        ImplementDropAssets implements
    )
    {
        _implements = implements;

        foreach (var row in rows.Values)
            if (!items.Exists(row.ItemId) || row.ItemCount == 0)
                throw new ResourceException("S_DungeonDropTable.json", $"Invalid item or amount on dungeon payout row {row.Id}.");

        _random = new DropTableAssets(rows.ToDictionary(pair => pair.Key, pair => (SDropTable)pair.Value), [], items);

        foreach (var row in system.Where(row => row.FixedDrop.Count > 0 && row.SubDrops.Count == 0 && row.DropGroupId.Count == 0))
        {
            var rewards = RewardStrings.Parse(row.Id, row.FixedDrop);
            if (rewards.Any(grant => !items.Exists(grant.ItemId))) continue;

            _fixed[row.Id] = rewards;
        }
    }

    public bool Exists(uint id) => _fixed.ContainsKey(id) || _random.Exists(id);

    public IReadOnlyList<ItemGrant> Roll(uint id, Random random)
    {
        if (id == 0) return [];
        if (_fixed.TryGetValue(id, out var rewards)) return rewards;
        if (_random.Exists(id)) return [.. _random.Roll(id, random), .. _implements.Roll(id, random)];

        throw new ResourceException("S_DungeonDropTable.json", $"Missing dungeon payout {id}.");
    }
}
