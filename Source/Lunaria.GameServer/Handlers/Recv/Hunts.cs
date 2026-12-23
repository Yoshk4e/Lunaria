using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHunts
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntBookQueryReq)]
    public Task<SCHuntBookQueryRsp> Book(NetContext ctx, CSHuntBookQueryReq req) => Task.FromResult(ctx.Player.HuntBookData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntBoardQueryReq)]
    public Task<SCHuntBoardQueryRsp> Board(NetContext ctx, CSHuntBoardQueryReq req) => Task.FromResult(ctx.Player.HuntBoardData(req.BoardId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntAcceptReq)]
    public Task<SCHuntAcceptRsp> Accept(NetContext ctx, CSHuntAcceptReq req) => Task.FromResult(ctx.Player.AcceptHunt(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntActivateReq)]
    public Task<SCHuntActivateRsp> Activate(NetContext ctx, CSHuntActivateReq req) => Task.FromResult(ctx.Player.ActivateHunt(req.HuntId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntGiveupReq)]
    public Task<SCHuntGiveUpRsp> GiveUp(NetContext ctx, CSHuntGiveUpReq req) => Task.FromResult(ctx.Player.GiveUpHunt(req.HuntId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntUnlockStageReq)]
    public Task<SCHuntUnlockStageRsp> Unlock(NetContext ctx, CSHuntUnlockStageReq req) =>
        Task.FromResult(ctx.Player.UnlockHuntStage(req.HuntId, req.StageId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHuntBoardColumnSpeedupReq)]
    public Task<SCHuntBoardColumnSpeedUpRsp> SpeedUp(NetContext ctx, CSHuntBoardColumnSpeedUpReq req) =>
        Task.FromResult(ctx.Player.SpeedUpHuntBoard(req.BoardId, req.ColumnIndex));
}
