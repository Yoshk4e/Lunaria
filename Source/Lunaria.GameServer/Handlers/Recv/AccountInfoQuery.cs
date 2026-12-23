using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAccountInfoQuery
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsAccountInfoQueryReq)]
    public Task<SCAccountInfoQueryRsp> OnPacket(NetContext ctx, CSAccountInfoQueryReq request) =>
        Task.FromResult(new SCAccountInfoQueryRsp {
            Result = 0,
            BaseInfo = ctx.Player.RoleInfo(ctx.Player.Roles.Active()!).BaseInfo
        });
}
