using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSilverCreatureReward
{
    [RequireLogin]
    // The 1.0 command enum names this client request SC_SILVER_CREATURE_REWARD_REQ.
    [GameHandler(EClientServerCmds.ScSilverCreatureRewardReq)]
    public async Task<SCSilverCreatureRewardRsp> OnPacket(NetContext ctx, CSSilverCreatureRewardReq req)
    {
        var (response, delivery) = ctx.Player.ClaimSilverCreatureInstituteRewards();
        if (response.Result == 0) await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);
        return response;
    }
}
