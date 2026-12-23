using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseBuy
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBuyHouseReq)]
    public Task<SCBuyHouseRsp> OnPacket(NetContext ctx, CSBuyHouseReq req)
    {
        var (code, info) = ctx.Player.BuyHouse(req.HouseId);

        return Task.FromResult(new SCBuyHouseRsp {
            Result = code, HouseInfo = info,
            HouseSysInfo = ctx.Player.Houses.ToSystemInfo()
        });
    }
}
