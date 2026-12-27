using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleRedeem(ILogger<HandleRedeem> logger)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRedeemReq)]
    public Task<SCRedeemRsp> OnPacket(NetContext ctx, CSRedeemReq req)
    {
        var result = ctx.Player.RedeemCode(req.Code.ToStringUtf8());
        logger.LogDebug("redeem code answered with {Result}", result);

        return Task.FromResult(new SCRedeemRsp { Result = (int)result });
    }
}
