using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTaskActivities
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskActivityDataReq)]
    public Task<SCTaskActivityDataRsp> Query(NetContext ctx, CSTaskActivityDataReq req) =>
        Task.FromResult(ctx.Player.TaskActivityData(req.ActivityId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskActivityRewardReq)]
    public Task<SCTaskActivityRewardRsp> Claim(NetContext ctx, CSTaskActivityRewardReq req) =>
        Task.FromResult(ctx.Player.ClaimActivityTask(req.ActivityTaskId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskActivityClaimAllReq)]
    public Task<SCTaskActivityClaimAllRsp> ClaimAll(NetContext ctx, CSTaskActivityClaimAllReq req) =>
        Task.FromResult(ctx.Player.ClaimAllActivityTasks(req.ActivityId));
}
