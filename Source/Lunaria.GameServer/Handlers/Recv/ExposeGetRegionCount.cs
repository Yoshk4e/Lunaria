using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleExposeGetRegionCount
{
    [RequireLogin(Reply = typeof(SCExposeGetRegionCount))]
    [GameHandler(EClientServerCmds.CsExposeGetRegionCount)]
    public Task<SCExposeGetRegionCount> OnPacket(NetContext ctx, CSExposeGetRegionCount req) =>
        Task.FromResult(ctx.Player.ExposeRegions(req.RegionIds));
}
