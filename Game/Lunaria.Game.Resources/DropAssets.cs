using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class DropAssets
{
    private readonly FrozenDictionary<uint, ItemGrant[]> _bundles;

    public DropAssets(IReadOnlyDictionary<string, PFixedDropTable> rows, IReadOnlyDictionary<string, PDropTableMono> packs)
    {
        var bundles = new Dictionary<uint, ItemGrant[]>();

        foreach (var group in rows.Values.Where(r => r.DropId != 0).GroupBy(r => r.DropId))
        {
            bundles[group.Key] = group
                .Where(r => r.ItemId != 0 && r.ItemCount > 0)
                .OrderBy(r => r.Id)
                .Select(r => new ItemGrant(r.ItemId, r.ItemCount))
                .ToArray();
        }

        if (bundles.Count == 0)
            throw new ResourceException("P_FixedDropTable.json", "p_fixeddroptable has no rows");

        // Store packs list their contents here. Rolled groups have no recovered rows.
        foreach (var pack in packs.Values.Where(row => row.FixedDrop.Count > 0 && row.SubDrops.Count == 0 && row.DropGroupId.Count == 0))
            if (!bundles.TryAdd(pack.Id, RewardStrings.Parse(pack.Id, pack.FixedDrop).ToArray()))
                throw new ResourceException("P_DropTable_Mono.json", $"drop {pack.Id} is also a fixed drop");

        _bundles = bundles.ToFrozenDictionary();
    }

    public int Count => _bundles.Count;

    public bool Exists(uint dropId) => _bundles.ContainsKey(dropId);

    public IReadOnlyList<ItemGrant> Bundle(uint dropId) =>
        _bundles.TryGetValue(dropId, out var bundle) ? bundle : [];

    public IReadOnlyList<ItemGrant> Bundles(IEnumerable<uint> dropIds) =>
        dropIds.SelectMany(Bundle).ToList();
}
