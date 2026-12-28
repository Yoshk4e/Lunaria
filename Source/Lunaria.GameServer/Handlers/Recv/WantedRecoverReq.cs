using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedRecoverReq
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedRecoverReq)]
    public Task<SCWantedRecoverRes> OnPacket(NetContext ctx, CSWantedRecoverReq req) =>
        Task.FromResult(new SCWantedRecoverRes { Result = ctx.Player.WantedRecover() });
}
