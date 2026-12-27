using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseInfo
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInfoReq)]
    public Task<SCHouseInfoRsp> OnPacket(NetContext ctx, CSHouseInfoReq req)
    {
        ctx.Player.AcceptHouseNotifications();
        ctx.Player.SettleHouseProduction(ctx.Player.UtcNow);
        ctx.Player.UnlockConditionedHouses(notify: false);
        var reply = new SCHouseInfoRsp { HouseSysInfo = ctx.Player.Houses.ToSystemInfo() };
        reply.HouseList.AddRange(ctx.Player.Houses.ToHouseInfoList(ctx.Player.UtcNow));
        return Task.FromResult(reply);
    }
}
