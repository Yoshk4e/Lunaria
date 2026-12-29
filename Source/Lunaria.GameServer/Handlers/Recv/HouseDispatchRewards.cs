using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseDispatchRewards
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsClaimDispatchRewardReq)]
    public async Task<SCClaimDispatchRewardRsp> Claim(NetContext ctx, CSClaimDispatchRewardReq req)
    {
        var result = ctx.Player.ClaimHouseDispatch(req.HouseId);
        await ctx.NotifyAsync(result.Delivery.Presentation).ConfigureAwait(false);

        return new SCClaimDispatchRewardRsp {
            Result = result.Code,
            HouseInfo = ctx.Player.Houses.ToHouseInfoList(ctx.Player.UtcNow).FirstOrDefault(house => house.HouseId == req.HouseId),
            HouseSysInfo = ctx.Player.Houses.ToSystemInfo(), DispatchRewards = { Items(result.Rewards) },
            EffectItemRewards = { Items(result.EffectRewards) },
            FragmentId = result.Fragment.FragmentId, FragmentCount = result.Fragment.Count, UnlockHouseId = result.Fragment.UnlockedHouseId
        };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBatchClaimDispatchRewardReq)]
    public async Task<SCBatchClaimDispatchRewardRsp> Batch(NetContext ctx, CSBatchClaimDispatchRewardReq req)
    {
        var reply = new SCBatchClaimDispatchRewardRsp();
        var eligible = ctx.Player.Houses.Houses.Keys.Where(id => ctx.Player.Houses.CheckDispatchReward(id, ctx.Player.UtcNow) == 0).ToArray();

        foreach (var house in eligible)
        {
            var result = ctx.Player.ClaimHouseDispatch(house);
            await ctx.NotifyAsync(result.Delivery.Presentation).ConfigureAwait(false);

            reply.ClaimResultList.Add(new BatchClaimDispatchRewardItem {
                HouseId = house, Result = result.Code,
                DispatchRewards = { Items(result.Rewards) }, EffectItemRewards = { Items(result.EffectRewards) },
                FragmentId = result.Fragment.FragmentId, FragmentCount = result.Fragment.Count, UnlockHouseId = result.Fragment.UnlockedHouseId
            });
        }
        reply.HouseInfoList.AddRange(ctx.Player.Houses.ToHouseInfoList(ctx.Player.UtcNow).Where(house => eligible.Contains(house.HouseId)));
        reply.HouseSysInfo = ctx.Player.Houses.ToSystemInfo();
        return reply;
    }

    private static IEnumerable<ItemIdCount> Items(IEnumerable<ItemGrant> rewards) => rewards.Select(item => new ItemIdCount {
        ItemId = item.ItemId, Count = item.Count
    });
}
