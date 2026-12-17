using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleActivities
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsActivityListReq)]
    public Task<SCActivityListRes> List(NetContext ctx, CSActivityListReq req) => Task.FromResult(ctx.Player.ActivityData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsActivityUnlockReq)]
    public Task<SCActivityUnlockRes> Unlock(NetContext ctx, CSActivityUnlockReq req) => Task.FromResult(ctx.Player.UnlockActivity(req.ActivityId));
}
