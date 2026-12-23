using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleChallengeStages
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChallengeStageDataReq)]
    public Task<SCChallengeStageDataRsp> Query(NetContext ctx, CSChallengeStageDataReq req) =>
        Task.FromResult(ctx.Player.ChallengeStageData(req.ActivityId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChallengeStageStartLevelReq)]
    public Task<SCChallengeStageStartLevelRsp> Start(NetContext ctx, CSChallengeStageStartLevelReq req) =>
        Task.FromResult(ctx.Player.StartChallengeStage(req.ActivityId, req.LevelId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChallengeStageFinishLevelReq)]
    public Task<SCChallengeStageFinishLevelRsp> Finish(NetContext ctx, CSChallengeStageFinishLevelReq req) =>
        Task.FromResult(ctx.Player.FinishChallengeStage(req.ActivityId, req.LevelId, req.Score));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChallengeStageRewardReq)]
    public Task<SCChallengeStageRewardRsp> Claim(NetContext ctx, CSChallengeStageRewardReq req) =>
        Task.FromResult(ctx.Player.ClaimChallengeStageRewards(req.ActivityId));
}
