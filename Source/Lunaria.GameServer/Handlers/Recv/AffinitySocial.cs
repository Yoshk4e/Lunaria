using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAffinitySocial
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityInviteStart)]
    public Task<SCResAffinityInviteStart> Invite(NetContext ctx, CSReqAffinityInviteStart req) => Task.FromResult(
        ctx.Player.StartAffinityInvite(req.CharUid, req.LocationId, req.ScenarioId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityAcceptDateTask)]
    public Task<SCResAffinityAcceptDateTask> Date(NetContext ctx, CSReqAffinityAcceptDateTask req) =>
        Task.FromResult(ctx.Player.AcceptAffinityDate(req.Id));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityRollbackTask)]
    public Task<SCResAffinityRollbackTask> Rollback(NetContext ctx, CSReqAffinityRollbackTask req) =>
        Task.FromResult(ctx.Player.RollbackAffinityTasks());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReadStage)]
    public Task<SCResAffinityReadStage> Stage(NetContext ctx, CSReqAffinityReadStage req) =>
        Task.FromResult(ctx.Player.ReadAffinityStage(req.CharUid, req.ReadStage));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReadIntel)]
    public Task<SCResAffinityReadIntel> Intel(NetContext ctx, CSReqAffinityReadIntel req) =>
        Task.FromResult(ctx.Player.ReadAffinityIntel(req.CharUid, req.IntelIds.ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReadVoice)]
    public Task<SCResAffinityReadVoice> Voice(NetContext ctx, CSReqAffinityReadVoice req) =>
        Task.FromResult(ctx.Player.ReadAffinityVoice(req.CharUid, req.VoiceIds.ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReadMemoirPhoto)]
    public Task<SCResAffinityReadMemoirPhoto> Photo(NetContext ctx, CSReqAffinityReadMemoirPhoto req) =>
        Task.FromResult(ctx.Player.ReadAffinityPhotos(req.CharUid, req.MemoirPhotoIds.ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinitySetCoverPhoto)]
    public Task<SCResAffinitySetCoverPhoto> Cover(NetContext ctx, CSReqAffinitySetCoverPhoto req) =>
        Task.FromResult(ctx.Player.SetAffinityCover(req.CharUid, req.MemoirPhotoId));
}
