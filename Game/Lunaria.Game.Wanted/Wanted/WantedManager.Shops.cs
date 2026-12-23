using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private void RestoreShops(RunState run, IReadOnlyList<WantedShopState> shops)
    {
        foreach (var shop in shops)
        {
            if (assets.Wanted.Shop(shop.Id) is null || shop.Stock.Distinct().Count() != shop.Stock.Count
                                                    || shop.Stock.Any(id => assets.WantedShops.Good(id) is not {} good
                                                                            || !assets.WantedShops.Groups(shop.Id)
                                                                                .Any(group => group.Id == good.Group))
                                                    || shop.Purchases.Any(pair => !shop.Stock.Contains(pair.Key)
                                                                                  || assets.WantedShops.Good(pair.Key)!.LimitNum > 0 &&
                                                                                  pair.Value > assets.WantedShops.Good(pair.Key)!.LimitNum))
                throw new InvalidDataException($"Invalid saved Wanted shop {shop.Id}.");

            run.Shops.Add(shop.Id, shop);
        }
    }

    public CmdWantedOneShop? ToShop(uint shopId)
    {
        if (_run is not {} run || Suspended || !HasNpc(WantedNpcType.Shop, shopId) || assets.Wanted.Shop(shopId) is null)
            return null;

        if (!run.Shops.TryGetValue(shopId, out var shop))
        {
            shop = DrawShop(run, shopId);
            run.Shops[shopId] = shop;
        }

        return new CmdWantedOneShop {
            ShopId = shopId, GoodsList = {
                shop.Stock.Select(id => new CmdWantedGoods {
                    GoodsId = id, BuyCount = shop.Purchases.GetValueOrDefault(id), Price = ShopPrice(assets.WantedShops.Good(id)!)
                })
            }
        };
    }

    private WantedShopState DrawShop(RunState run, uint shopId)
    {
        var stock = new List<uint>();
        var resources = new HashSet<(WantedShopResource, uint)>();

        foreach (var group in assets.WantedShops.Groups(shopId))
        {
            var candidates = assets.WantedShops.Group(group.Id).Where(good => CanReceiveGood(run, good, 1)).ToList();

            while (candidates.Count > 0 && stock.Count(id => assets.WantedShops.Good(id)!.Group == group.Id) < group.Count)
            {
                var index = _random.Next(candidates.Count);
                var good = candidates[index];
                candidates.RemoveAt(index);
                if (resources.Add((good.ShopType, good.ResourceId))) stock.Add(good.Id);
            }
        }
        return new(shopId, stock.ToArray(), new Dictionary<uint, uint>());
    }

    private bool CanReceiveGood(RunState run, PWPShop good, uint count) => good.ShopType switch {
        WantedShopResource.Bless => count == 1 && !run.Blesses.Contains(good.ResourceId)
                                               && assets.Wanted.Bless(good.ResourceId) is {} bless &&
                                               AwardUnlocked(bless.LockType, bless.LockParam),
        WantedShopResource.Relic => count == 1 && !run.Relics.Contains(good.ResourceId)
                                               && assets.Wanted.Relic(good.ResourceId) is {} relic &&
                                               AwardUnlocked(relic.LockType, relic.LockParam),
        WantedShopResource.Creature => (ulong)run.Bionics.Count + count <= assets.Wanted.CreatureMaxCount
                                       && IsConditionMet(assets.Wanted.Creature(good.ResourceId)!.UnlockCondition),
        WantedShopResource.Gem => assets.WantedGems.Get(good.ResourceId) is { ModeType: WantedGemForm.Base } gem
                                  && GemAvailable(run, gem) && (ulong)run.Gems.Inventory.GetValueOrDefault(gem.Id) + count <= gem.GemLevelMax
                                  && assets.WantedGems.Pool(assets.Wanted.Entry(run.EntryId)!.WpGemGroup).Any(row => row.GemId == gem.Id),
        _ => false
    };

    public (int Result, CmdWantedGoods? Goods) BuyShopGood(uint shopId, uint goodsId, uint count)
    {
        if (_run is not {} run) return ((int)EnmTextCode.EnmTextWantedNotInWanted, null);

        if (Suspended || !HasNpc(WantedNpcType.Shop, shopId) || !run.Shops.TryGetValue(shopId, out var shop)
            || !shop.Stock.Contains(goodsId) || assets.WantedShops.Good(goodsId) is not {} good)
            return ((int)EnmTextCode.EnmTextWantedShopGoodsNotExists, null);

        var bought = shop.Purchases.GetValueOrDefault(goodsId);
        var totalCount = (ulong)bought + count;

        if (count == 0 || totalCount > uint.MaxValue || good.LimitNum > 0 && totalCount > good.LimitNum
            || !CanReceiveGood(run, good, count))
            return ((int)EnmTextCode.EnmTextWantedShopGoodsCountNotEnough, null);

        var price = ShopPrice(good);
        var cost = (ulong)price * count;
        if (cost > run.CoinsCurrent) return ((int)EnmTextCode.EnmTextWantedShopMoneyNotEnough, null);

        SpendCoins((uint)cost);
        for (uint index = 0; index < count; index++) ReceiveGood(run, good);
        var purchases = shop.Purchases.ToDictionary();
        purchases[goodsId] = (uint)totalCount;
        run.Shops[shopId] = shop with { Purchases = purchases };
        FlushEffectAwards(notify: true);
        return (0, new CmdWantedGoods { GoodsId = goodsId, BuyCount = (uint)totalCount, Price = price });
    }

    private void ReceiveGood(RunState run, PWPShop good)
    {
        switch (good.ShopType)
        {
            case WantedShopResource.Bless: run.Blesses.Add(good.ResourceId); break;
            case WantedShopResource.Relic: AcquireRelic(run, good.ResourceId); break;
            case WantedShopResource.Creature: AddBionics(good.ResourceId); break;
            case WantedShopResource.Gem: ObtainGem(run, PreviewGem(run, good.ResourceId)); break;
            default: throw new InvalidOperationException($"Unsupported Wanted shop resource {good.ShopType}.");
        }
    }

    private uint ShopPrice(PWPShop good) => checked((uint)((long)good.CostNum
        * Math.Max(0, RateScale + Modifier(WantedAttribute.ShopBuyPriceRate)) / RateScale));
}
