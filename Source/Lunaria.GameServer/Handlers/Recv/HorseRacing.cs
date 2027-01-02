using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHorseRacing
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqHorseTrackInfo)]
    public Task<SCResHorseTrackInfo> Query(NetContext ctx, CSReqHorseTrackInfo req) => Task.FromResult(ctx.Player.HorseRaces.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqUnlockHorseTrack)]
    public Task<SCResUnlockHorseTrack> Unlock(NetContext ctx, CSReqUnlockHorseTrack req) =>
        Task.FromResult(ctx.Player.UnlockHorseTrack(req.TrackId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqJoinHorseTrack)]
    public Task<SCResJoinHorseTrack> Join(NetContext ctx, CSReqJoinHorseTrack req) =>
        Task.FromResult(ctx.Player.JoinHorseTrack(req.TrackId, req.CharacterId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqHorseTrackLoadingInfo)]
    public Task<SCResHorseTrackLoadingInfo> Loading(NetContext ctx, CSReqHorseTrackLoadingInfo req) =>
        Task.FromResult(ctx.Player.HorseTrackLoading());

    // The client leaves CharacterId empty here, the rider is the one it joined with.
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqStartHorseRace)]
    public Task<SCResStartHorseRace> Start(NetContext ctx, CSReqStartHorseRace req) =>
        Task.FromResult(ctx.Player.StartHorseRace(req.TrackId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqPauseHorseRace)]
    public Task<SCResPauseHorseRace> Pause(NetContext ctx, CSReqPauseHorseRace req) =>
        Task.FromResult(new SCResPauseHorseRace { Result = ctx.Player.PauseHorseRace(req.TrackId, true), TrackId = req.TrackId });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqUnpauseHorseRace)]
    public Task<SCResUnpauseHorseRace> Unpause(NetContext ctx, CSReqUnpauseHorseRace req) =>
        Task.FromResult(new SCResUnpauseHorseRace { Result = ctx.Player.PauseHorseRace(req.TrackId, false), TrackId = req.TrackId });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqReportNpcFinish)]
    public Task<SCResReportNpcFinish> Npc(NetContext ctx, CSReqReportNpcFinish req) =>
        Task.FromResult(ctx.Player.HorseRaceNpcFinish(req.TrackId, req.NpcId, req.FinishTime));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqSubmitHorseRaceResult)]
    public Task<SCResSubmitHorseRaceResult> Finish(NetContext ctx, CSReqSubmitHorseRaceResult req) =>
        Task.FromResult(ctx.Player.SubmitHorseRace(req.TrackId, req.FinishTime));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHorseRaceClaimReplayRewardReq)]
    public Task<SCHorseRaceClaimReplayRewardRsp> ReplayReward(NetContext ctx, CSHorseRaceClaimReplayRewardReq req) =>
        Task.FromResult(ctx.Player.ClaimHorseReplay(req.TrackId, req.ClaimTimes));
}
