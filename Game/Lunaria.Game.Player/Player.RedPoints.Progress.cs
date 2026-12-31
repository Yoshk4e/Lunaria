using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RefreshProgressRedPoints(DateTimeOffset now)
    {
        RedPoints.SyncDynamic(ServerRedPoint.Letter, Affinities.Save.Letters
            .Where(letter => letter.DeliveredAt > 0 && letter.ReadAt == 0).Select(letter => (ulong)letter.Id));
        RedPoints.SyncStatic(ServerRedPoint.GuideReward, assets.Guides.All
            .Where(id => assets.Guides.BrowseRewardOf(id) != 0 && !Guides.IsRead(id) && Guides.CheckRead([id], IsGlobalConditionMet) == 0)
            .Select(id => (ulong)id));
        RedPoints.SyncStatic(ServerRedPoint.FollowReward, Enumerable.Range(1, FollowRewards.Save.Followed.Count)
            .Where(id => FollowRewards.CheckClaim([(uint)id]) == 0).Select(id => (ulong)id));
        RedPoints.SyncDynamic(ServerRedPoint.NewbieStageReward, assets.Newbies.Stages
            .Where(id => Newbies.CheckStageClaim(id) == 0).Select(id => (ulong)id));
        RedPoints.SyncDynamic(ServerRedPoint.NewbieTaskReward, assets.Newbies.Tasks
            .Where(row => Newbies.CheckTaskClaim(row.Id) == 0).Select(row => (ulong)row.Id));
        // Selecting a task in the quest panel marks it read, so a task the panel does not list would keep the dot forever.
        RedPoints.SyncDynamic(ServerRedPoint.TaskNew, Tasks.Processing.Values
            .Where(task => assets.Tasks.ListedInPanel(task.Type, task.TaskId) && !assets.Hunts.OwnsTask(task.Type, task.TaskId))
            .Select(task => (ulong)task.TaskId));

        RedPoints.SyncDynamic(ServerRedPoint.CompendiumNew, Memories.Save.UnlockedEntries.Select(id => (ulong)id));
        RedPoints.SyncDynamic(ServerRedPoint.CaseReward, Cases.States.Values
            .Where(state => !state.Hidden && Cases.CheckReward(state.CaseId) == 0).Select(state => (ulong)state.CaseId));
        RedPoints.SyncDynamic(ServerRedPoint.CaseCluesReady, Cases.States.Values
            .Where(state => !state.Hidden && Cases.HasStageCluesReady(state))
            .Select(state => (ulong)state.CaseId));

        RefreshCombatRewardRedPoints();
        RefreshGachaRedPoints(now);
        RefreshActivityRedPoints(now);
    }

    private void RefreshCombatRewardRedPoints()
    {
        var abysses = assets.Abyss.All.Where(row => AbyssAccess(row.Id) == 0).ToArray();
        RedPoints.SyncDynamic(ServerRedPoint.AbyssReward, abysses.Where(row => Abyss.Claimable(row.Id).Count > 0)
            .Select(row => (ulong)row.Id));
        RedPoints.SyncDynamic(ServerRedPoint.AbyssRotation, abysses.Where(row => row.StartTime.Length != 0)
            .Select(row => (ulong)row.Id));

        RedPoints.SyncDynamic(ServerRedPoint.WantedBattlePassReward, BattlePasses.Passes.Keys
            .Where(id => BattlePasses.CheckOpen(id) == 0 && BattlePasses.ClaimableLevels(id).Count > 0).Select(id => (ulong)id));
        RefreshWantedCredit();
        RedPoints.SyncStatic(ServerRedPoint.WantedCreditRefresh, IsSystemUnlocked((uint)SystemFunction.WantedPosterDailyActivity)
            ? [(ulong)Wanted.Progress.Week] : []);
        RedPoints.SyncStatic(ServerRedPoint.WantedCreditReward, Wanted.ClaimableCredit
            .Select(id => ((ulong)Wanted.Progress.Week << 32) | id));
        RedPoints.SyncDynamic(ServerRedPoint.WantedEntry, assets.Wanted.AllPosters.SelectMany(assets.Wanted.EntriesOf)
            .Where(entry => Wanted.IsEntryUnlocked(entry.Id)).Select(entry => (ulong)entry.Id));
        RedPoints.SyncStatic(ServerRedPoint.WantedTalent, assets.WantedProgress.Nodes.Where(node => Wanted.CheckActivateTalent(node.Id) == 0)
            .Select(node => (ulong)node.Id));

        var groups = assets.Dungeons.Groups.Where(row => Dungeons.GroupState(row.Id) != EnmDungeonsGroupState.EdgsDefault)
            .Select(row => row.Id).ToHashSet();
        // The Agenda never lists groups without an unlock condition, so their mark could not be cleared.
        RedPoints.SyncDynamic(ServerRedPoint.DungeonGroup, assets.Dungeons.Groups
            .Where(row => row.UnlockCondition != 0 && groups.Contains(row.Id)).Select(row => (ulong)row.Id));
        RedPoints.SyncDynamic(ServerRedPoint.DungeonNew, assets.Dungeons.Dungeons.Where(row =>
                groups.Contains(row.DungeonGroupId) && Dungeons.GroupState(row.DungeonGroupId) == EnmDungeonsGroupState.EdgsUnlock
                && IsGlobalConditionMet(row.UnlockCondition)
                && IsGlobalConditionMet(assets.Dungeons.TypeInstance(row.DungeonTypeId)!.UnlockCondition))
            .Select(row => row.Id));

        RedPoints.SyncDynamic(ServerRedPoint.BalatroCharacter, assets.Balatro.UnlockedCharacters(Houses.System.IntelLevel, Balatro.Save.PassedLevels)
            .Except(assets.Balatro.UnlockedCharacters(0, [])).Select(id => (ulong)id));
    }

    private void RefreshGachaRedPoints(DateTimeOffset now)
    {
        var banners = assets.Gacha.Banners.Where(banner => banner.Open(now) && !GachaLocked(banner.Id)).ToArray();
        RedPoints.SyncDynamic(ServerRedPoint.GachaTab, banners.Where(banner => banner.Availability.Start is not null)
            .Select(banner => (ulong)banner.Id));
        RedPoints.SyncDynamic(ServerRedPoint.GachaRebate, banners.Where(banner => {
            var pool = Gacha.State(banner.Id);
            return assets.Gacha.Rebates(banner.Id).Any(tier => tier.DrawCount > pool.ClaimedRebateThrough && tier.DrawCount <= pool.Total);
        }).Select(banner => (ulong)banner.Id));
        RedPoints.SyncDynamic(ServerRedPoint.GachaSelfSelect, banners.Where(banner => {
            var pool = Gacha.State(banner.Id);
            return banner.Rules.SelfSelectDraws > 0 && pool.Total >= banner.Rules.SelfSelectDraws && !pool.SelfSelectClaimed;
        }).Select(banner => (ulong)banner.Id));
    }

    private void RefreshActivityRedPoints(DateTimeOffset now)
    {
        var activity = ActivityContext();
        var visible = assets.Activities.All.Where(row => row.Invalid == 0 && row.ShowLock <= activity.Level).ToArray();
        var running = visible.Where(row => Activities.IsOpen(row.Id, activity) && !ActivityCompleted(row.Id)).ToArray();
        RedPoints.SyncDynamic(ServerRedPoint.ActivityNew, running.Where(row => assets.Activities.Window(row.Id).Start is not null)
            .Select(row => (ulong)row.Id));
        RedPoints.SyncDynamic(ServerRedPoint.ActivityUnlock, visible.Where(row => Activities.IsUnlockable(row.Id, activity))
            .Select(row => (ulong)row.Id));
        RedPoints.SyncDynamic(ServerRedPoint.ActivityReward, running.Where(row => row.Type switch {
            ActivityType.SignIn => SignIn.HasClaimableDay(row.Id),
            ActivityType.Task => TaskActivities.Claimable(row.Id, now).Count > 0,
            ActivityType.ChallengeStage => ChallengeStages.Claimable(row.Id).Count > 0,
            _ => false
        }).Select(row => (ulong)row.Id));

        // The cumulative purchase UI registers business ID 1 for the promotion notice.
        RedPoints.SyncDynamic(ServerRedPoint.MonthCardReward,
            assets.MonthlyPurchaseRewards.IsOpen(now) && !BigMonthCards.Save.MonthlyPurchaseRewardClaimed ? [1UL] : []);
    }
}
