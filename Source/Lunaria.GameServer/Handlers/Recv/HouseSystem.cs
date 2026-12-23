using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseSystem
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUnlockHouseReq)]
    public Task<SCUnlockHouseRsp> Unlock(NetContext ctx, CSUnlockHouseReq req)
    {
        var (code, info) = ctx.Player.UnlockHouse(req.HouseId);
        return Task.FromResult(new SCUnlockHouseRsp { Result = code, HouseInfo = info });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUpgradeHouseSysReq)]
    public Task<SCUpgradeHouseSysRsp> Upgrade(NetContext ctx, CSUpgradeHouseSysReq req)
    {
        var code = ctx.Player.UpgradeHouseSystem();
        return Task.FromResult(new SCUpgradeHouseSysRsp { Result = code, HouseSysInfo = ctx.Player.Houses.ToSystemInfo() });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsClaimHouseTargetGroupRewardReq)]
    public async Task<SCClaimHouseTargetGroupRewardRsp> Claim(NetContext ctx, CSClaimHouseTargetGroupRewardReq req)
    {
        var (code, group, delivery) = ctx.Player.ClaimHouseTargetReward();
        await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);
        var reply = new SCClaimHouseTargetGroupRewardRsp { Result = code, GroupId = group };

        if (code == 0)
        {
            reply.Items.AddRange(ctx.Assets.Houses.Rewards(group)
                .Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        }
        return reply;
    }
}
