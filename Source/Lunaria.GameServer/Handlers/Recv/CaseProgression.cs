using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCaseProgression
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCasePublishReq)]
    public Task<SCCasePublishRsp> Publish(NetContext ctx, CSCasePublishReq req) => Task.FromResult(ctx.Player.PublishCase(req.CaseId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseBackReq)]
    public Task<SCCaseBackRsp> Back(NetContext ctx, CSCaseBackReq req) => Task.FromResult(ctx.Player.BackCase(req.CaseId, req.BackType));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseClueUnputReq)]
    public Task<SCCaseClueUnPutRsp> Unput(NetContext ctx, CSCaseClueUnPutReq req) => Task.FromResult(ctx.Player.UnputCaseClue(req.ClueId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseClueDeduceReq)]
    public Task<SCCaseClueDeduceRsp> Deduce(NetContext ctx, CSCaseClueDeduceReq req) => Task.FromResult(ctx.Player.DeduceCaseClues(req.ClueIds));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseMarkVideoPlayedReq)]
    public Task<SCCaseMarkVideoPlayedRsp> Video(NetContext ctx, CSCaseMarkVideoPlayedReq req) => Task.FromResult(ctx.Player.MarkCaseVideo(req.CaseId, req.VideoPlayid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseClaimRewardReq)]
    public async Task<SCCaseClaimRewardRsp> Reward(NetContext ctx, CSCaseClaimRewardReq req)
    {
        var (response, delivery) = ctx.Player.ClaimCaseReward(req.CaseId);
        if (response.Result == 0) await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);
        return response;
    }
}
