using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleOutsideAttribDetailsQuery
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsOutsideAttribDetailsQueryReq)]
    public Task<SCOutsideAttribDetailsQueryRsp> Query(NetContext ctx, CSOutsideAttribDetailsQueryReq req) =>
        Task.FromResult(ctx.Player.OutsideAttributeDetails(req.InstId));
}
