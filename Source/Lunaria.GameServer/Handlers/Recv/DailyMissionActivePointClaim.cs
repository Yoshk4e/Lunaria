using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDailyMissionActivePointClaim
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDailyMissionActivepointClaim)]
    public Task<SCDailyMissionActivePointClaim> OnPacket(NetContext ctx, CSDailyMissionActivePointClaim req)
    {
        return Task.FromResult(ctx.Player.ClaimDailyMissionPoints());
    }
}
