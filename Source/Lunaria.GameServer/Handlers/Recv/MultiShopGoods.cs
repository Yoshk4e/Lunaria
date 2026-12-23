using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleMultiShopGoods
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMultiShopGoods)]
    public Task<SCMultiShopGoods> OnPacket(NetContext ctx, CSMultiShopGoods req)
    {
        var response = new SCMultiShopGoods { Result = 0 };

        foreach (var id in req.ShopIds.Distinct())
        {
            if (id <= 0 || !ctx.Player.Shop.ShopExists((uint)id))
                return Task.FromResult(new SCMultiShopGoods { Result = (int)EnmTextCode.EnmTextShopNotExsit });

            var shop = new ShopInfo { ShopId = id, NextRefreshTime = ctx.Player.Shop.NextRefreshTime((uint)id, ctx.Player.UtcNow) };

            if (ctx.Player.IsGlobalConditionMet(ctx.Assets.Shops.UnlockCondition((uint)id)))
                shop.Goods.AddRange(ctx.Player.Shop.GoodsInfo((uint)id, ctx.Player.UtcNow, ctx.Player.Houses.System.IntelLevel));
            response.ShopInfos.Add(shop);
        }
        return Task.FromResult(response);
    }
}
