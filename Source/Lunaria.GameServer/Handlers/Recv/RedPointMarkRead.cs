using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleRedPointMarkRead
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqRedpointMarkread)]
    public Task<SCRedPointMarkRead> OnPacket(NetContext ctx, CSRedPointMarkRead req)
    {
        return Task.FromResult(ctx.Player.RedPoints.MarkRead(req));
    }
}
