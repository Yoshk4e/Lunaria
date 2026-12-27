using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private bool _houseShopRequested;

    public HouseShopInfo GetHouseShop()
    {
        using var operationTime = BeginOperation();
        Houses.PrepareShop(UtcNow, RandomSources.Loot);
        _houseShopRequested = true;
        return Houses.ShopInfo();
    }

    public (int Code, HouseShopInfo? Info, RewardDelivery? Delivery) BuyHouseShopGood(uint itemId)
    {
        using var operationTime = BeginOperation();
        Houses.PrepareShop(UtcNow, RandomSources.Loot);
        var (good, bought) = Houses.ShopOffer(itemId);
        if (good is null)
            return ((int)EnmTextCode.EnmTextHouseShopGoodsNotExist, null, null);
        if (bought)
            return ((int)EnmTextCode.EnmTextHouseShopGoodsAlreadyBought, null, null);

        RewardDelivery? delivery = null;
        var code = Purchase([], [((int)HouseManager.HouseCurrency, good.Price)], () => {
            Houses.RecordShopPurchase(good, RandomSources.Loot);
            delivery = GrantRewards([new ItemGrant(good.ItemId, good.ItemCount)], EnmItemReason.EnmItemChangeHouseShopBuyGoods);
            return 0;
        });

        return code != 0 ? ((int)EnmTextCode.EnmTextHouseShopCurrencyNotEnough, null, null) : (0, Houses.ShopInfo(), delivery);
    }

    public (int Code, HouseShopInfo? Info) RefreshHouseShop()
    {
        using var operationTime = BeginOperation();
        Houses.PrepareShop(UtcNow, RandomSources.Loot);
        var price = Houses.ShopRefreshPrice;
        var code = Purchase([], price == 0 ? [] : [((int)HouseManager.HouseCurrency, price)], () => {
            Houses.RefreshShop(RandomSources.Loot);
            return 0;
        });

        return code != 0 ? ((int)EnmTextCode.EnmTextHouseShopCurrencyNotEnough, null) : (0, Houses.ShopInfo());
    }

    private SCUpdateHouseShopInfoNtf? HouseShopCrossDay(DateTimeOffset now) =>
        _houseShopRequested && Houses.AdvanceShopDay(now) ? new() { MemberShip = Houses.ShopMembership() } : null;
}
