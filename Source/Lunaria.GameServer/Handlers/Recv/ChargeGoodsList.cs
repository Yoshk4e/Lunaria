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

            reply.GoodsList.Add(new ChargeGoodsCfg {
                GoodsId = good.Id,
                ChargeType = (uint)good.ChargeType,
                SubId = good.SubId,
                Currency = ByteString.CopyFromUtf8("GEM"),
                Price = ByteString.CopyFromUtf8(offer.Price.ToString(System.Globalization.CultureInfo.InvariantCulture))
            });
        }

        return Task.FromResult(reply);
    }
}
