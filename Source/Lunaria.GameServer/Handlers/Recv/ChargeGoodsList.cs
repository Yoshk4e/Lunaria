using Google.Protobuf;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleChargeGoodsList
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChargeGoodsList)]
    public Task<SCChargeGoodsList> OnPacket(NetContext ctx, CSChargeGoodsList req)
    {
        var reply = new SCChargeGoodsList { Result = 0 };

        foreach (var good in ctx.Assets.Charge.Offered)
        {
            var offer = ctx.Assets.Charge.Offer(good.Id, ctx.Player.IsFirstChargeOf(good.Id), ctx.Assets.Policy.MonthCardBindDiamondPrice)!;

            var goods = new ChargeGoodsCfg {
                GoodsId = good.Id,
                ChargeType = (uint)good.ChargeType,
                SubId = good.SubId
            };

            // Without a server price the client shows the regional price of its own tables.
            if (!ctx.Assets.Charge.IsFree)
            {
                goods.Currency = ByteString.CopyFromUtf8(offer.Currency);
                goods.Price = ByteString.CopyFromUtf8(offer.Price.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            reply.GoodsList.Add(goods);
        }

        return Task.FromResult(reply);
    }
}
