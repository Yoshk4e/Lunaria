using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCheckTeleport
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqCheckTeleport)]
    public Task<SCResCheckTeleport> OnPacket(NetContext ctx, CSReqCheckTeleport request) =>
        Task.FromResult(new SCResCheckTeleport {
            TeleportId = request.TeleportId,
            Result = (uint)ctx.Player.Map.CheckTeleport(request.TeleportId, request.Location)
        });
}
