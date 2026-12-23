using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed partial class BalatroAssets
{
    private Dictionary<uint, uint[]> _shops = [];
    private Dictionary<uint, PBalatroShopDropTable[]> _pools = [];

    private void InitializeShops(GameData data)
    {
        _shops = data.PBalatroShopTable.Values.ToDictionary(row => row.ShopId,
            row => new[] { row.Slot1DropId, row.Slot2DropId, row.Slot3DropId, row.Slot4DropId });

        _pools = data.PBalatroShopDropTable.Values.GroupBy(row => row.DropId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());

        if (_shops.Values.SelectMany(slots => slots).Any(id => !_pools.ContainsKey(id))
            || _pools.Values.Any(pool => pool.All(row => row.Value == 0))
            || _pools.Values.SelectMany(rows => rows).Any(row => !HasItem(row.Type, row.SkuId)))
            throw new ResourceException("Scarlet Gambit shops", "Unknown pool or item");
    }

    public bool HasItem(BalatroItemType type, uint id) => type switch {
        BalatroItemType.Joker => _jokers.ContainsKey(id),
        BalatroItemType.Planet => _planets.ContainsKey(id),
        BalatroItemType.Tarot => _tarots.ContainsKey(id),
        BalatroItemType.Spectral => Enum.IsDefined((BalatroSpectral)id),
        _ => false
    };

    public uint Price(BalatroItemType type, uint id, BalatroEdition edition, bool buy) => type switch {
        BalatroItemType.Joker => (buy ? _jokers[id].BuyPrice : _jokers[id].SellPrice)[checked((int)edition - 1)],
        BalatroItemType.Planet => buy ? _planets[id].BuyPrice : _planets[id].SellPrice,
        BalatroItemType.Tarot => buy ? _tarots[id].BuyPrice : _tarots[id].SellPrice,
        BalatroItemType.Spectral => SpectralPrice((BalatroSpectral)id, buy),
        _ => throw new ResourceException("Scarlet Gambit prices", $"Unsupported item type {type}")
    };

    // SMC_Common_Balatro.SpectralsTable supplies these prices, rather than a binary table.
    private static uint SpectralPrice(BalatroSpectral id, bool buy)
    {
        const uint CommonBuy = 4, CommonSell = 2, RareBuy = 6, RareSell = 3;
        return id is BalatroSpectral.Wraith or BalatroSpectral.BlackHole ? buy ? RareBuy : RareSell : buy ? CommonBuy : CommonSell;
    }

    public IReadOnlyList<BalatroShopItem> RollShop(BalatroRunInfo run, Random random, Func<uint, bool> jokerUnlocked, bool useFirstPlayShop)
    {
        // The run points at the next blind; shops are configured on the round just won.
        var field = Round(run.LevelId, checked(run.RoundIndex - 1)) ??
                    throw new ResourceException("Scarlet Gambit shop", "Unknown completed round");
        var id = useFirstPlayShop && field.FirstShopId != 0 ? field.FirstShopId : field.ShopId;
        var used = run.Inventory.Where(row => row.ItemType == (uint)BalatroItemType.Joker).Select(row => _jokers[row.ItemId].Type).ToHashSet();
        var result = new List<BalatroShopItem>();

        foreach (var pool in _shops[id])
        {
            var choices = _pools[pool].Where(row => row.Value > 0 && (row.Type != BalatroItemType.Joker
                                                                      || jokerUnlocked(row.SkuId) && !used.Contains(_jokers[row.SkuId].Type)))
                .ToArray();
            // The Lua fallback pool is absent in this export; an exhausted fixed slot has no item.
            if (choices.Length == 0) continue;

            var selected = choices[WeightedIndex(choices.Select(row => row.Value).ToArray(), random)];

            var edition = selected.Type == BalatroItemType.Joker ?
                (BalatroEdition)(WeightedIndex(selected.EditionValue, random) + 1) :
                BalatroEdition.Normal;
            var item = new BalatroShopItem { ItemType = (uint)selected.Type, ItemId = selected.SkuId };

            if (selected.Type == BalatroItemType.Joker)
            {
                item.Edition = (uint)edition;
                item.IsEternal = WeightedIndex(selected.TagValue, random) != 0;
            }
            result.Add(item);
            if (selected.Type == BalatroItemType.Joker) used.Add(_jokers[selected.SkuId].Type);
        }
        return result;
    }

    private static int WeightedIndex(IReadOnlyList<uint> weights, Random random)
    {
        var total = weights.Sum(weight => (long)weight);
        if (total == 0) return 0;

        var roll = random.NextInt64(total);

        for (var index = 0; index < weights.Count; index++)
        {
            roll -= weights[index];
            if (roll < 0) return index;
        }
        throw new InvalidOperationException("Scarlet Gambit weight selection failed");
    }
}
