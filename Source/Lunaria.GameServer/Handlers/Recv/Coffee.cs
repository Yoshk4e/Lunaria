using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCoffee
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCoffeeStageInfo)]
    public Task<SCResCoffeeStageInfo> Query(NetContext ctx, CSReqCoffeeStageInfo req) => Task.FromResult(ctx.Player.CoffeeData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCoffeeGetActiveStage)]
    public Task<SCResCoffeeGetActiveStage> Active(NetContext ctx, CSReqCoffeeGetActiveStage req) =>
        Task.FromResult(ctx.Player.ActiveCoffeeStage());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCoffeeStartStage)]
    public Task<SCResCoffeeStartStage> Start(NetContext ctx, CSReqCoffeeStartStage req) =>
        Task.FromResult(ctx.Player.StartCoffee(req.StageId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCoffeeFinishStage)]
    public Task<SCResCoffeeFinishStage> Finish(NetContext ctx, CSReqCoffeeFinishStage req) => Task.FromResult(ctx.Player.FinishCoffee(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCoffeeClaimReward)]
    public Task<SCResCoffeeClaimReward> Claim(NetContext ctx, CSReqCoffeeClaimReward req) =>
        Task.FromResult(ctx.Player.ClaimCoffeeReplay(req.StageId, req.ReceiveTimes));
}
