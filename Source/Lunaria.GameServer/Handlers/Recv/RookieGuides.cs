using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleRookieGuides
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRookieGuideInfosReq)]
    public Task<SCRookieGuideInfosRes> Query(NetContext ctx, CSRookieGuideInfosReq req) =>
        Task.FromResult(ctx.Player.Guides.RookieData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRookieGuideStepStartReq)]
    public Task<SCRookieGuideStepStartRes> Start(NetContext ctx, CSRookieGuideStepStartReq req) =>
        Task.FromResult(ctx.Player.StartRookieGuide(req.GuideId, req.StepId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRookieGuideStepCompleteReq)]
    public Task<SCRookieGuideStepCompleteRes> Complete(NetContext ctx, CSRookieGuideStepCompleteReq req) =>
        Task.FromResult(ctx.Player.CompleteRookieGuide(req.GuideId, req.StepId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRookieGuideEventModifyReq)]
    public Task<SCRookieGuideEventModifyRes> Events(NetContext ctx, CSRookieGuideEventModifyReq req) =>
        Task.FromResult(ctx.Player.ModifyRookieGuideEvents(req.GuideId, req.IndexCompleted.ToArray()));
}
