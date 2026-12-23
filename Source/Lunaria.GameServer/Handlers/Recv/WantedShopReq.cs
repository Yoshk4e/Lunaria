using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedShopReq
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedShopReq)]
    public Task<SCWantedShopRes> OnPacket(NetContext ctx, CSWantedShopReq req)
    {
        var shop = ctx.Player.QueryWantedShop(req.ShopId);

        return Task.FromResult(new SCWantedShopRes {
            Result = shop is null ? (int)EnmTextCode.EnmTextWantedShopGoodsNotExists : 0, Shop = shop
        });
    }
}
