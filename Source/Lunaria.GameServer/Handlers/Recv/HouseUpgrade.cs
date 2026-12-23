using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseUpgrade
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUpgradeHouseReq)]
    public Task<SCUpgradeHouseRsp> OnPacket(NetContext ctx, CSUpgradeHouseReq req)
    {
        var (code, info) = ctx.Player.UpgradeHouse(req.HouseId);

        return Task.FromResult(new SCUpgradeHouseRsp {
            Result = code, HouseInfo = info,
            HouseSysInfo = ctx.Player.Houses.ToSystemInfo()
        });
    }
}
