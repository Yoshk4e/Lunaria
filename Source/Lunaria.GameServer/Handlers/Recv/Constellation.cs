using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleConstellation
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsConstellationQueryReq)]
    public Task<SCConstellationQueryRsp> Query(NetContext ctx, CSConstellationQueryReq req) =>
        Task.FromResult(ctx.Player.QueryConstellations());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsConstellationActiveReq)]
    public Task Activate(NetContext ctx, CSConstellationActiveReq req)
    {
        ctx.Player.ActivateConstellation(req.UniqueId, req.Point);
        return Task.CompletedTask;
    }
}
