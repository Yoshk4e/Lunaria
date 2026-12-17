using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAchievementReward
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsAchievementClaimReward)]
    public async Task<SCAchievementClaimReward> OnPacket(NetContext ctx, CSAchievementClaimReward req)
    {
        var (response, delivery) = ctx.Player.ClaimAchievementRewards(req.AllAchievementIds, req.AllAchievementGroupIds);
        if (response.Result != 0) return response;
        await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);

        return response;
    }
}
