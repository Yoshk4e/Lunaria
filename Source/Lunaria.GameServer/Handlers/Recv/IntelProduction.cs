using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleIntelProduction
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsIntelCenterInfoReq)]
    public Task<SCIntelCenterInfoRsp> Info(NetContext ctx, CSIntelCenterInfoReq req) => Task.FromResult(ctx.Player.IntelCenterInfo());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsClaimIntelIncomeReq)]
    public async Task<SCClaimIntelIncomeRsp> Claim(NetContext ctx, CSClaimIntelIncomeReq req)
    {
        var (code, details, delivery) = ctx.Player.ClaimIntelIncome();
        await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);
        var coinItem = ctx.Assets.Items.CurrencyItemFor((int)MoneyType.IntelCoin);

        return new SCClaimIntelIncomeRsp {
            Result = code, Details = { details },
            TotalIncome = checked((uint)details.Sum(detail => (long)detail.Income
                                                              + detail.TimedItems.Where(item => item.ItemId == coinItem)
                                                                  .Sum(item => (long)item.Count)))
        };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsIntelUpgradeReq)]
    public async Task<SCIntelUpgradeRsp> Upgrade(NetContext ctx, CSIntelUpgradeReq req)
    {
        var (code, delivery, rewards) = ctx.Player.UpgradeIntelCenter();
        await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);

        return new SCIntelUpgradeRsp {
            Result = code, NewLevel = ctx.Player.Houses.System.IntelLevel,
            TotalIntelCoinEarned = ctx.Player.Houses.System.IntelExperience,
            Rewards = { rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        };
    }
}
