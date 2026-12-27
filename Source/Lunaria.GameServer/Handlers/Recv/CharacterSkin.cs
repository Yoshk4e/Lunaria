using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterSkin
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterChangeSkinReq)]
    public Task<SCCharacterChangeSkinRsp> Change(NetContext ctx, CSCharacterChangeSkinReq req) =>
        Task.FromResult(ctx.Player.ChangeCharacterSkin(req.InstId, req.SkinId));
}
