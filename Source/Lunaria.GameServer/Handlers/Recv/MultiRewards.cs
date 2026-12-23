using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleMultiRewards
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMultiRewardActivityDataReq)]
    public Task<SCMultiRewardActivityDataRsp> Query(NetContext ctx, CSMultiRewardActivityDataReq req) =>
        Task.FromResult(ctx.Player.MultiRewardData(req.ActivityId));
}
