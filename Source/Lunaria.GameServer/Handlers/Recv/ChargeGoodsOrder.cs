using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleChargeGoodsOrder
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChargeGoodsOrder)]
    public async Task OnPacket(NetContext ctx, CSChargeGoodsOrder req)
    {
        var outcome = ctx.Player.BuyChargeGoods(req.GoodsId, req.RequestId);

        if (outcome.Code != 0)
        {
            await ctx.SendAsync(new SCChargeGoodsOrder { Result = outcome.Code, GoodsId = req.GoodsId, RequestId = req.RequestId })
                .ConfigureAwait(false);
            return;
        }

        if (outcome.Delivery is not null)
        {
            await ctx.NotifyAsync(outcome.Delivery.Presentation)
                .ConfigureAwait(false);
        }

        // The goods are already delivered, so the client must not open its cashier. A success without a cashier payload
        // is reported as an order anomaly; this code is in C_PayMentNoPopupErrorTable and closes the order silently.
        await ctx.SendAsync(new SCChargeGoodsOrder {
            Result = (int)EnmTextCode.EnmTextSystemDisabledByAdmin,
            GoodsId = req.GoodsId,
            RequestId = req.RequestId,
            Currency = ByteString.CopyFromUtf8(outcome.Currency),
            Price = ByteString.CopyFromUtf8(outcome.Price.ToString(System.Globalization.CultureInfo.InvariantCulture))
        }).ConfigureAwait(false);

        // The local checkout delivers at once, so the store screens are told about it without waiting for a cashier.
        await ctx.SendAsync(new SCChargeFinish { Result = 0, GoodsId = req.GoodsId })
            .ConfigureAwait(false);

        switch (ctx.Assets.Charge.TypeOf(req.GoodsId))
        {
            case ChargeType.ChargeMoney:
                await ctx.NotifyAsync(new SCMoneyChargeGoodsListNtf { GoodsList = { ctx.Player.MoneyChargeGoods() } })
                    .ConfigureAwait(false);
                break;
            case ChargeType.StoreGift:
                const uint tab = (uint)ChargeType.StoreGift;
                await ctx.NotifyAsync(new SCStoreGoodsListNtf { ChargeType = tab, Goods = { ctx.Player.StoreGoods(tab) } })
                    .ConfigureAwait(false);
                break;
        }
    }
}
