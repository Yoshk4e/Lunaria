using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleNpcInteractions
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNpcInteractRecordGetData)]
    public Task<SCNpcInteractRecordGetData> Data(NetContext ctx, CSNpcInteractRecordGetData req) =>
        Task.FromResult(ctx.Player.NpcInteractionData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNpcInteractRecordTrigger)]
    public Task<SCNpcInteractRecordTrigger> Trigger(NetContext ctx, CSNpcInteractRecordTrigger req) =>
        Task.FromResult(ctx.Player.ReportNpcInteraction(req.Record));
}
