using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseShop
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseShopInfoReq)]
    public Task<SCHouseShopInfoRsp> Info(NetContext ctx, CSHouseShopInfoReq req) =>
        Task.FromResult(new SCHouseShopInfoRsp { Result = 0, HouseShopInfo = ctx.Player.GetHouseShop() });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRefreshHouseShopGoodsReq)]
    public Task<SCRefreshHouseShopGoodsRsp> Refresh(NetContext ctx, CSRefreshHouseShopGoodsReq req)
    {
        var (code, info) = ctx.Player.RefreshHouseShop();
        return Task.FromResult(new SCRefreshHouseShopGoodsRsp { Result = code, HouseShopInfo = info });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBuyHouseShopGoodsReq)]
    public async Task<SCBuyHouseShopGoodsRsp> Buy(NetContext ctx, CSBuyHouseShopGoodsReq req)
    {
        var (code, info, delivery) = ctx.Player.BuyHouseShopGood(req.ItemId);
        if (delivery is not null)
            await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);

        return new SCBuyHouseShopGoodsRsp { Result = code, HouseShopInfo = info };
    }
}
