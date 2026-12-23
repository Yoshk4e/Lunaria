using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBlackboards
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBlackboardQueryReq)]
    public Task<SCBlackboardQueryRsp> Query(NetContext ctx, CSBlackboardQueryReq req) =>
        Task.FromResult(ctx.Player.QueryBlackboards(req.GroupId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBlackboardUpdateReq)]
    public Task<SCBlackboardUpdateRsp> Update(NetContext ctx, CSBlackboardUpdateReq req) => Task.FromResult(ctx.Player.UpdateBlackboards(req));
}
