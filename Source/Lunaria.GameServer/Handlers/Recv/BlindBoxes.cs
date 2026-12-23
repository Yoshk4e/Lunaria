using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBlindBoxes
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBlindboxActivityDataReq)]
    public Task<SCBlindboxActivityDataRsp> Query(NetContext ctx, CSBlindboxActivityDataReq req) =>
        Task.FromResult(ctx.Player.BlindBoxData(req.ActivityId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBlindboxDrawReq)]
    public Task<SCBlindboxDrawRsp> Draw(NetContext ctx, CSBlindboxDrawReq req) => Task.FromResult(ctx.Player.DrawBlindBox(req.ActivityId));
}
