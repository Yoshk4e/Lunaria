using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private static readonly TimeSpan StocksDotInterval = TimeSpan.FromHours(12);
    private static readonly TimeSpan StocksDotLoginInterval = TimeSpan.FromHours(1);

    private void RefreshHouseRedPoints(DateTimeOffset now)
    {
        RedPoints.SyncStatic(ServerRedPoint.HouseLevel,
            IsSystemUnlocked((uint)SystemFunction.RealtySystem) && Houses.CheckSystemUpgrade() == 0 ? [Houses.System.Level] : []);
        // The claim cooldown is only minutes long, so the dot waits longer. The first list after login uses the shorter wait.
        var stocksWait = RedPoints.HasAdvertised ? StocksDotInterval : StocksDotLoginInterval;
        var showStocks = RedPoints.Static.Contains((uint)ServerRedPoint.HouseStocks) || Houses.SinceIncomeClaim(now) >= stocksWait;
        RedPoints.SyncStatic(ServerRedPoint.HouseStocks, showStocks && Houses.CheckClaimIncome(now) == 0
            ? [(ulong)Houses.System.LastClaimTime] : []);
        RedPoints.SyncStatic(ServerRedPoint.HouseDispatch, Houses.Houses.Values
            .Where(house => assets.HouseDispatch.Get(house.HouseId) is not null && Houses.CheckDispatchReward(house.HouseId, now) == 0)
            .Select(house => ((ulong)house.DispatchTime << 32) | house.HouseId));
        RedPoints.SyncStatic(ServerRedPoint.IntelUpgrade,
            IsSystemUnlocked((uint)SystemFunction.IntelCenterUI) && Houses.CheckIntelUpgrade() == 0 ? [Houses.System.IntelLevel] : []);
        RedPoints.SyncStatic(ServerRedPoint.IntelClaim, Houses.CheckIntelClaim(now) == 0
            ? [(ulong)Houses.System.LastIntelClaimTime] : []);

        RefreshInteriorRedPoints();
    }

    private void RefreshInteriorRedPoints()
    {
        RedPoints.SyncStatic(ServerRedPoint.HouseInteriorTaskReward, IsSystemUnlocked((uint)SystemFunction.HomesteadHandbookUI)
            ? assets.InteriorTasks.Tasks.Where(row => InteriorTasks.CheckTaskClaim(row.Id) == 0).Select(row => (ulong)row.Id << 1)
                .Concat(assets.InteriorTasks.Chapters
                    .Where(row => InteriorTasks.CheckChapterClaim(row.ChapterId, row.FinishTaskCount) == 0)
                    .Select(row => ((ulong)row.ChapterId << 1) | 1))
            : []);

        RedPoints.SyncStatic(ServerRedPoint.HouseButlerPeriodicFull, Butlers.Production.Timers.Where(IsFullButlerReward)
            .Select(timer => ((ulong)timer.Started << 32) | ((ulong)timer.House << 8) | timer.Group));
        RedPoints.SyncStatic(ServerRedPoint.HouseButlerSkillUpgradable, assets.Butlers.Groups.Where(CanAffordButlerUpgrade)
            .Select(group => ((ulong)group << 32) | Butlers.Level(group, Houses.IsOwned)));
    }

    private bool IsFullButlerReward(ButlerTimer timer)
    {
        if (!Houses.IsOwned(timer.House) || (timer.Items.Count == 0 && !timer.Experience.Any(entry => entry.Amount > 0)))
            return false;

        var level = Math.Min(Butlers.Level(timer.Group, Houses.IsOwned), assets.Butlers.HouseCap(timer.House, timer.Group));
        if (assets.Butlers.Skill(timer.Group, level) is not { } skill || !ButlerManager.Periodic(skill.SkillEffectType))
            return false;

        var rule = assets.Butlers.Periodic(skill);
        return timer.ProducedSeconds + rule.IntervalSeconds > rule.StorageSeconds;
    }

    private bool CanAffordButlerUpgrade(uint group)
    {
        if (Butlers.CheckUpgrade(group, Houses.IsOwned, ButlerProgress) != 0) return false;

        var next = assets.Butlers.Skill(group, Butlers.Level(group, Houses.IsOwned) + 1)!;
        var cost = assets.Butlers.Cost(group, next.SkillLevel);
        return next.DefaultUnlock || Bag.CanAfford(cost.Items) && cost.Money.All(price => Wallet.CanAfford(price.MoneyType, price.Amount));
    }
}
