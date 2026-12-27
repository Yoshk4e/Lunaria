using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleStoreGoods
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsStoreGoodsListReq)]
    public Task<SCStoreGoodsListRsp> List(NetContext ctx, CSStoreGoodsListReq req) => Task.FromResult(new SCStoreGoodsListRsp {
        Result = StoreAssets.IsStoreTab(req.ChargeType) ? 0 : (int)EnmTextCode.EnmTextChargeInvalidParam,
        ChargeType = req.ChargeType,
        Goods = { ctx.Player.StoreGoods(req.ChargeType) }
    });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsStoreGoodsBuyReq)]
    public async Task Buy(NetContext ctx, CSStoreGoodsBuyReq req)
    {
        var (code, delivery) = ctx.Player.BuyStoreGoods(req.ChargeType, req.Id, req.Num);

        await ctx.SendAsync(new SCStoreGoodsBuyRsp { Result = code, ChargeType = req.ChargeType, Id = req.Id, Num = req.Num })
            .ConfigureAwait(false);

        if (delivery is null)
            return;

        await ctx.NotifyAsync(delivery.Presentation)
            .ConfigureAwait(false);
        await ctx.NotifyAsync(new SCStoreGoodsListNtf { ChargeType = req.ChargeType, Goods = { ctx.Player.StoreGoods(req.ChargeType) } })
            .ConfigureAwait(false);
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMoneyChargeGoodsListReq)]
    public Task<SCMoneyChargeGoodsListRsp> MoneyPacks(NetContext ctx, CSMoneyChargeGoodsListReq req) =>
        Task.FromResult(new SCMoneyChargeGoodsListRsp { GoodsList = { ctx.Player.MoneyChargeGoods() } });
}
