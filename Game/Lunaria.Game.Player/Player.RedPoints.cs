using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private (ulong Id, ulong Expires)[] _redPointFriendApplications = [];

    public void SetFriendApplicationRedPoints(IEnumerable<FriendApplyData> applications) =>
        SetFriendApplicationRedPoints(applications.Select(row => (row.ProfileData.Uid, row.ExpireTime)).ToArray());

    public void SetFriendApplicationRedPoints((ulong Id, ulong Expires)[] applications) =>
        _redPointFriendApplications = applications;

    public SCRedPointList RedPointData()
    {
        using var operation = BeginOperation();
        RefreshAchievements();
        RefreshRedPoints();
        return RedPoints.Query();
    }

    public SCRedPointMarkRead MarkRedPointsRead(CSRedPointMarkRead request)
    {
        using var operation = BeginOperation();
        var reply = RedPoints.MarkRead(request);
        var bagItems = reply.UpdatedDynamicReadList.Where(row => row.RedPointId == (uint)ServerRedPoint.NewBagItem)
            .SelectMany(row => row.BussinessIds).Where(id => id <= uint.MaxValue).Select(id => (uint)id);
        Bag.ClearNewFlags(bagItems);
        return reply;
    }

    private void RefreshRedPoints()
    {
        var now = UtcNow.ToUnixTimeSeconds();
        RedPoints.SyncStatic(ServerRedPoint.Mail, Mails.Entries
            .Where(mail => (mail.ExpireTime == 0 || mail.ExpireTime > now) && (!mail.Open || mail.HasUnclaimed))
            .Select(mail => (ulong)mail.MailId));
        RedPoints.SyncStatic(ServerRedPoint.Achievement, Achievements.UnclaimedRedPointSources());
        RedPoints.SyncStatic(ServerRedPoint.LevelReward, IsSystemUnlocked((uint)SystemFunction.LevelRewardUI)
            ? PlayerLevelRewards.Claimable(Progress.TeamLevel, LevelRewardTaskFinished, milestones: false).Select(row => (ulong)row.Level)
            : []);
        RedPoints.SyncStatic(ServerRedPoint.Warrant, CurrentBigMonthCard() is { } period
            ? BigMonthCards.UnclaimedRedPointSources(period, BigMonthCardFeature)
            : []);
        RedPoints.SyncDynamic(ServerRedPoint.UnlockFeature, assets.Unlocks.RedPointFeatures
            .Where(id => GlobalEvents.FeatureMet(id, CurrentGlobalProgress)).Select(id => (ulong)id));
        RedPoints.SyncDynamic(ServerRedPoint.BagItem, Bag.All().Where(stack => stack.Count > 0
                && (stack.ExpireTime == 0 || stack.ExpireTime > now)
                && assets.Items.Get(stack.ItemId) is { RedPointType: 1 }).Select(stack => (ulong)stack.ItemId));
        RedPoints.SetDynamic(ServerRedPoint.NewBagItem, Bag.All().Where(stack => stack.IsNew && stack.Count > 0
                && (stack.ExpireTime == 0 || stack.ExpireTime > now)
                && assets.Items.Get(stack.ItemId) is { RedPointType: 0 })
            .Select(stack => (ulong)stack.ItemId));
        RedPoints.SyncDynamic(ServerRedPoint.FriendApplication, _redPointFriendApplications
            .Where(application => application.Expires > (ulong)now).Select(application => application.Id));
        RefreshHouseRedPoints(UtcNow);
        RefreshProgressRedPoints(UtcNow);
        RefreshCharacterRedPoints();
        RefreshStoreRedPoints(UtcNow);
    }
}
