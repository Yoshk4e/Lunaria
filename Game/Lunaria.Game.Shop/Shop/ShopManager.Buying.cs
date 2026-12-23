using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Shop;

public sealed partial class ShopManager : TrackedObject
{
    public (int Code, IReadOnlyList<BasketLine>? Lines) CheckBasket(
        uint shopId,
        IEnumerable<(uint GoodId, uint Count)> basket
    )
    {
        if (!ShopExists(shopId))
        {
            Log.Flag("shop basket refused, shop {ShopId} does not exist", shopId);
            return ((int)EnmTextCode.EnmTextShopNotExsit, null);
        }

        var wants = new SortedDictionary<uint, ulong>();

        foreach (var (goodId, count) in basket)
        {
            if (goodId == 0 || count == 0)
                return ((int)EnmTextCode.EnmTextShopInvalidBoughtNum, null);

            wants[goodId] = wants.GetValueOrDefault(goodId) + count;
        }

        if (wants.Count == 0)
            return ((int)EnmTextCode.EnmTextShopInvalidBoughtNum, null);

        var lines = new List<BasketLine>(wants.Count);

        foreach (var (goodId, count) in wants)
        {
            if (GoodInShop(shopId, goodId) is not {} good)
            {
                Log.Flag("shop basket refused, good {GoodId} is not stocked in shop {ShopId}", goodId, shopId);
                return ((int)EnmTextCode.EnmTextShopGoodsNotExsit, null);
            }

            if (WalletCurrency(good.CostId) is null)
            {
                Log.Flag("shop basket refused, good {GoodId} cost {CostId} is excluded by wallet-only checkout", goodId, good.CostId);
                return ((int)EnmTextCode.EnmTextShopGoodsPayTypeError, null);
            }

            if (!assets.Items.Exists(good.ItemId))
                return ((int)EnmTextCode.EnmTextShopGoodsNotExsit, null);

            if (count > uint.MaxValue)
                return ((int)EnmTextCode.EnmTextShopInvalidBoughtNum, null);

            if (good.ItemNum * count > uint.MaxValue)
                return ((int)EnmTextCode.EnmTextShopInvalidBoughtNum, null);

            lines.Add(new BasketLine(goodId, (uint)count, good));
        }

        return (0, lines);
    }

    public BasketPrice PriceOf(IReadOnlyList<BasketLine> lines, bool needsSatiety)
    {
        var currencies = new SortedDictionary<int, UInt128>();
        var grants = new List<ItemGrant>(lines.Count);
        UInt128 satiety = 0;

        foreach (var line in lines)
        {
            UInt128 units = line.Count;

            var currency = WalletCurrency(line.Good.CostId)
                           ?? throw new InvalidOperationException($"Good {line.Good.Id} cannot use wallet-only checkout.");
            currencies[currency] = currencies.GetValueOrDefault(currency) + line.Good.CostNum * units;
            grants.Add(new ItemGrant(line.Good.ItemId, line.Good.ItemNum * line.Count));
            satiety += units;
        }

        var price = currencies
            .Select(pair => (pair.Key, pair.Value > (UInt128)long.MaxValue ? long.MaxValue : (long)pair.Value))
            .ToList();
        var satietyCost = needsSatiety ? satiety > (UInt128)long.MaxValue ? long.MaxValue : (long)satiety : 0;

        return new BasketPrice(price, grants, satietyCost,
            currencies.Values.Any(v => v > (UInt128)long.MaxValue) || needsSatiety && satiety > (UInt128)long.MaxValue);
    }

    // Monetization is disabled; checkout accepts only currencies backed by the local wallet.
    private int? WalletCurrency(uint costId) => assets.Items.MoneyTypeOf(costId)
                                                ?? (costId <= int.MaxValue && assets.Items.IsMoneyType((int)costId) ? (int)costId : null);

    public sealed record BasketLine(uint GoodId, uint Count, ShopGood Good);

    public sealed record BasketPrice(
        IReadOnlyList<(int MoneyType, long Amount)> Currencies,
        IReadOnlyList<ItemGrant> Grants,
        long Satiety,
        bool ExceedsBalanceLimit = false
    );
}
