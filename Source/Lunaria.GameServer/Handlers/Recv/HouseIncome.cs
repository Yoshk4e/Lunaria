using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;


public sealed class HandleHouseIncome
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsClaimHouseIncomeReq)]
    public async Task<SCClaimHouseIncomeRsp> OnPacket(NetContext ctx, CSClaimHouseIncomeReq req)
    {
        var (code, delivery) = ctx.Player.ClaimHouseIncome();
        await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);

        var reply = new SCClaimHouseIncomeRsp { Result = code, HouseSysInfo = ctx.Player.Houses.ToSystemInfo() };
        reply.HouseInfoList.AddRange(ctx.Player.Houses.ToHouseInfoList(ctx.Player.UtcNow));
        return reply;
    }
}
