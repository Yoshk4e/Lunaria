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

    [RequireLogin(Reply = typeof(SCUpgradeHouseSysRsp))]
    [GameHandler(EClientServerCmds.CsUpgradeHouseSysReq)]
    public async Task Upgrade(NetContext ctx, CSUpgradeHouseSysReq req)
    {
        var code = ctx.Player.UpgradeHouseSystem();

        // The client compares this reply with the level it still holds to show the level-up screen, so the queued
        // SC_HOUSE_SYS_CHANGE_NTF has to follow it.
        await ctx.SendSnapshotAsync(new SCUpgradeHouseSysRsp { Result = code, HouseSysInfo = ctx.Player.Houses.ToSystemInfo() })
            .ConfigureAwait(false);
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
