using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSigninActivityReward
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsSigninActivityReward)]
    public async Task<SCSignInActivityReward> OnPacket(NetContext ctx, CSSignInActivityReward req)
    {
        var (response, delivery) = ctx.Player.ClaimSignInReward(req.ActivityId);
        if (response.Result == 0)
            await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);

        return response;
    }
}
