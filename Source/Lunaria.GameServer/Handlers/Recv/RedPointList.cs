using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleRedPointList(SocialViews social)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqRedpointList)]
    public async Task<SCRedPointList> OnPacket(NetContext ctx, CSRedPointList req)
    {
        var role = ctx.Player.Roles.Active()!.Id;
        ctx.Player.SetFriendApplicationRedPoints(await social.IncomingApplicationRedPointsAsync(role));
        return ctx.Player.RedPointData();
    }
}
