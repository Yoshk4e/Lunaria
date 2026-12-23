using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleNewbies
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNewbieGetDataRequest)]
    public Task<SCNewbieGetDataResponse> Query(NetContext ctx, CSNewbieGetDataRequest req) => Task.FromResult(ctx.Player.NewbieData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNewbieClaimNewbieRewardRequest)]
    public Task<SCNewbieClaimNewbieRewardResponse> ClaimTask(NetContext ctx, CSNewbieClaimNewbieRewardRequest req) =>
        Task.FromResult(ctx.Player.ClaimNewbieTask(req.NewbieId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNewbieClaimStageRewardRequest)]
    public Task<SCNewbieClaimStageRewardResponse> ClaimStage(NetContext ctx, CSNewbieClaimStageRewardRequest req) =>
        Task.FromResult(ctx.Player.ClaimNewbieStage(req.StageId));
}
