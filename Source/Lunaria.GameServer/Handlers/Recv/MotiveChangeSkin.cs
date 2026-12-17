using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleMotiveChangeSkin
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMotiveChangeSkinReq)]
    public Task<SCMotiveChangeSkinRsp> OnPacket(NetContext ctx, CSMotiveChangeSkinReq req)
    {
        return Task.FromResult(ctx.Player.ChangeMotiveSkin(req.MotiveUniqId, req.SkinId));
    }
}
