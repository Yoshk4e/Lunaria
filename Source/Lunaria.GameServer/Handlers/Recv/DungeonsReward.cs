using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsReward
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGetReward)]
    public async Task<SCGetReward> OnPacket(NetContext ctx, CSGetReward req)
    {
        if (req.Id is null || req.Id.BusinessType != (int)EnmRewardBusinessType.EnmRewardBusinessDungeons)
            return new() { Result = (int)EnmTextCode.EnmTextWrongParam, Method = req.Method, Id = req.Id };

        var outcome = ctx.Player.ClaimDungeonReward(req.Id.BusinessParam, (EnmRewardGetMethod)req.Method);
        if (outcome.Result == 0) await ctx.NotifyAsync(outcome.Delivery.Presentation).ConfigureAwait(false);

        return new() {
            Result = outcome.Result, Method = req.Method, Id = req.Id,
            Items = { ctx.Player.RewardItems(outcome.Items) }, ExtraItems = { ctx.Player.RewardItems(outcome.ExtraItems) },
            MultiActItems = { ctx.Player.RewardItems(outcome.ActivityItems) }
        };
    }
}
