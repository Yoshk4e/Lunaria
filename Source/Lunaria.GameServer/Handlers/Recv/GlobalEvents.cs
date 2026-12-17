using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleGlobalEvents
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUnlockDataGet)]
    public Task<SCUnlockDataGet> Unlocks(NetContext ctx, CSUnlockDataGet req) =>
        Task.FromResult(ctx.Player.UnlockData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUnlockFeaturePlayAnimationReq)]
    public Task<SCUnlockFeaturePlayAnimationRsp> ReadFeature(NetContext ctx, CSUnlockFeaturePlayAnimationReq req) =>
        Task.FromResult(ctx.Player.ReadUnlockFeature(req.FeatureId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProgressEventTrigger)]
    public Task<SCProgressEventTrigger> Progress(NetContext ctx, CSProgressEventTrigger req) =>
        Task.FromResult(ctx.Player.TriggerGlobalEvent(req.Event, req.Args.ToArray()));
}
