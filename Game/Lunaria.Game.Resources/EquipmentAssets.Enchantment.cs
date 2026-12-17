using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum EquipmentEnchantPoolType
{
    General = 1,
    Guaranteed = 2
}

public sealed partial class EquipmentAssets
{
    private Dictionary<uint, PMainEquipmentEnchantPoolTable[]> _pools = [];
    private PMainEquipmentEnchantRandTable[] _poolWeights = [];

    private void InitializeEnchantment()
    {
        _pools = _assets.PMainEquipmentEnchantPoolTable.Values.GroupBy(row => row.PoolId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        _poolWeights = _assets.PMainEquipmentEnchantRandTable.Values.ToArray();
    }

    public bool EnchantExists(uint id) => _enchants.ContainsKey(id);
    public uint EnchantMax(uint id) => _enchantFactors.Keys.Where(key => key.Id == _enchants[id].UpgradeId).Max(key => key.Level);

    public uint DrawEnchant(uint id, uint count, IReadOnlyList<EquipmentEnchant> slots, Random random)
    {
        var interval = _constants[EquipmentConstant.MainEquipmentEnchantSubsistenceAllowance];
        // The backend's pity reset rule is unavailable; use the configured interval against total rolls.
        var guaranteed = interval > 0 && count % interval == 0;
        var pools = _poolWeights.Where(pool => guaranteed
                ? pool.PoolType == EquipmentEnchantPoolType.Guaranteed && _main[id].EnchantPools.Contains(pool.PoolId)
                : pool.PoolType == EquipmentEnchantPoolType.General)
            .Where(pool => EligibleEnchants(pool.PoolId, slots, guaranteed).Any()).ToArray();
        if (pools.Length == 0)
            throw new ResourceException("P_MainEquipmentEnchantRandTable.json", $"no eligible enchantment pool for equipment {id}");
        var selected = Pick(pools, row => row.Weight, random);
        return Pick(EligibleEnchants(selected.PoolId, slots, guaranteed).ToArray(), row => row.Weight, random).EnchantId;
    }

    private IEnumerable<PMainEquipmentEnchantPoolTable> EligibleEnchants(uint pool, IReadOnlyList<EquipmentEnchant> slots, bool guaranteed) =>
        Require(_pools, pool, "P_MainEquipmentEnchantPoolTable.json")
            .Where(row => row.Weight > 0 && (!guaranteed || row.Effective)
                && !slots.Any(slot => slot.Id == row.EnchantId && slot.Level >= EnchantMax(row.EnchantId)));

    private static T Pick<T>(IReadOnlyList<T> rows, Func<T, uint> weight, Random random)
    {
        var total = rows.Sum(row => (long)weight(row));
        if (total <= 0)
            throw new ResourceException("equipment enchantment", "pool has no positive weight");
        var roll = random.NextInt64(total);
        foreach (var row in rows)
        {
            roll -= weight(row);
            if (roll < 0)
                return row;
        }
        throw new InvalidOperationException("Equipment enchantment selection exceeded its pool");
    }
}
