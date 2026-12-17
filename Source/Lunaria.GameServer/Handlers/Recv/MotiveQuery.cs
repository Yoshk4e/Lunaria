using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleMotiveQuery(ILogger<HandleMotiveQuery> logger)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMotiveQuery)]
    public Task<SCMotiveQuery> OnPacket(NetContext ctx, CSMotiveQuery req)
    {
        var reply = ctx.Player.MotiveData(req.Page);
        logger.LogDebug("motive query: page {Page}/{PageMax}, {Count} entries", reply.PageCur, reply.PageMax, reply.MotiveElems.Count);
        return Task.FromResult(reply);
    }
}
