using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAbyss
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssInfo)]
    public Task<SCResAbyssInfo> Query(NetContext ctx, CSReqAbyssInfo req) => Task.FromResult(ctx.Player.AbyssData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssEnter)]
    public Task<SCResAbyssEnter> Enter(NetContext ctx, CSReqAbyssEnter req) => Task.FromResult(ctx.Player.EnterAbyss(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssEnterAlready)]
    public Task<SCResAbyssEnterAlready> Arrived(NetContext ctx, CSReqAbyssEnterAlready req) => Task.FromResult(ctx.Player.EnterAbyssAlready());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssProgressUpdate)]
    public Task<SCResAbyssProgressUpdate> Progress(NetContext ctx, CSReqAbyssProgressUpdate req) =>
        Task.FromResult(ctx.Player.UpdateAbyssProgress(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssFinish)]
    public Task<SCResAbyssFinish> Finish(NetContext ctx, CSReqAbyssFinish req) => Task.FromResult(ctx.Player.FinishAbyss(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAbyssStarAward)]
    public Task<SCResAbyssStarAward> Claim(NetContext ctx, CSReqAbyssStarAward req) =>
        Task.FromResult(ctx.Player.ClaimAbyssRewards(req.AbyssId));
}
