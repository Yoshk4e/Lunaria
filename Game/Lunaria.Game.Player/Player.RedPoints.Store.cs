using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RefreshStoreRedPoints(DateTimeOffset now)
    {
        RedPoints.Add((uint)ServerRedPoint.ShopGoodsRefreshed, Shop.DrainRestocks(now).Select(id => (ulong)id));

        var timedGoods = assets.Store.Goods((uint)ChargeType.StoreGift).Concat(assets.Store.Goods((uint)ChargeType.StoreItem))
            .Where(good => good.OnShelfTime != 0 && good.Available(now) && MeetsStoreRequirement(good) && NeedsTraitCopies(good)
                && StoreStock(good, now) > 0 && (good.MoneyType is not null
                    || assets.Policy.StoreGiftBindDiamondPrices.ContainsKey(good.Row.CurrencyParam) || assets.Charge.IsFree))
            .ToArray();
        RedPoints.SyncDynamic(ServerRedPoint.ChargeGoodsNew, timedGoods.Select(good => (ulong)good.Id));
        RedPoints.SyncDynamic(ServerRedPoint.ChargeGoodsTabNew, timedGoods.Select(good => (ulong)good.Row.ChargeType));

        var gifts = SignGifts.Save.Purchased.Where(gift => SignGifts.CheckClaim(gift.GiftId) == 0).ToArray();
        RedPoints.SyncDynamic(ServerRedPoint.ChargeGoodsReward, gifts.Select(gift => (ulong)gift.GiftId));
        RedPoints.SyncDynamic(ServerRedPoint.ChargeGoodsTabReward, gifts.Length > 0 ? [(ulong)ChargeType.CumulativeSignGift] : []);
    }
}
