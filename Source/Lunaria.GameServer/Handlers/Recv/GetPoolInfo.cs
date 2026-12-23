using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleGetPoolInfo
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGetPoolInfoReq)]
    public Task<SCGetPoolInfo> OnPacket(NetContext ctx, CSGetPoolInfo req)
    {
        return Task.FromResult(ctx.Player.GetPoolInfo(req.PoolId, ctx.Player.UtcNow));
    }
}
