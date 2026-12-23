using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleGachaClaims
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGachaRebateClaimReq)]
    public async Task<SCGachaRebateClaimRsp> Rebate(NetContext ctx, CSGachaRebateClaimReq req)
    {
        var (response, rewards) = ctx.Player.ClaimGachaRebates(req.PoolId, req.CountTrigger);
        await ctx.NotifyAsync(rewards.Presentation).ConfigureAwait(false);
        return response;
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGachaSelfSelectClaimReq)]
    public async Task<SCGachaSelfSelectClaimRsp> SelfSelect(NetContext ctx, CSGachaSelfSelectClaimReq req)
    {
        var (response, rewards) = ctx.Player.ClaimGachaSelfSelect(req.PoolId, req.SelectedItemId);
        await ctx.NotifyAsync(rewards.Presentation).ConfigureAwait(false);
        return response;
    }
}
