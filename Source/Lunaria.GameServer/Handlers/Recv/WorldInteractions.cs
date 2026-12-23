using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWorldInteractions
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsInteractstateAllDataReq)]
    public Task<SCInteractStateAllDataRSP> Data(NetContext ctx, CSInteractStateAllDataREQ req) =>
        Task.FromResult(ctx.Player.Interactions.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsInteractstateUpdateReq)]
    public Task<SCInteractStateUpdateRSP> Update(NetContext ctx, CSInteractStateUpdateREQ req) =>
        Task.FromResult(ctx.Player.UpdateInteraction(req.InteractState));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsInteractstateDelReq)]
    public Task<SCInteractStateDelRSP> Delete(NetContext ctx, CSInteractStateDelREQ req) =>
        Task.FromResult(ctx.Player.DeleteInteraction(req.Type, req.InstId));
}
