using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private TaskActivityContext TaskActivityContext()
    {
        ResetDailyMissionsIfDue();
        var context = ActivityContext();

        return new(UtcNow, id => Activities.IsOpen(id, context),
            (type, args) => GlobalEvents.Progress(type, args, CurrentGlobalProgress), DailyMissions.ActivePoint);
    }

    private void RefreshTaskActivities()
    {
        var dailyResets = new HashSet<uint>();
        var resets = TaskActivities.Refresh(TaskActivityContext(), dailyResets);
        RedPoints.Add((uint)ServerRedPoint.ActivityDailyRefresh, dailyResets.Select(id => (ulong)id));

        if (resets.Count > 0)
            _changes.Add(new SCTaskActivityResetNtf {
                ActivityList = {
                    resets.Select(id => new TaskActivityInfo { ActivityId = id, ActivityData = { TaskActivities.Query(id, UtcNow) } })
                }
            });
    }

    private int TaskActivityAccess(uint activity) => !assets.TaskActivities.HasActivity(activity) ?
        (int)EnmTextCode.EnmTextActivityIdInvalid :
        Activities.AccessCode(activity, ActivityContext());

    public SCTaskActivityDataRsp TaskActivityData(uint activity)
    {
        using var operation = BeginOperation();
        var code = TaskActivityAccess(activity);
        if (code != 0) return new() { Result = code, ActivityId = activity };

        RefreshTaskActivities();
        return new() { ActivityId = activity, ActivityData = { TaskActivities.Query(activity, UtcNow) } };
    }

    public SCTaskActivityRewardRsp ClaimActivityTask(uint task)
    {
        using var operation = BeginOperation();

        if (assets.TaskActivities.Task(task) is not { } row)
            return new() { Result = (int)EnmTextCode.EnmTextTaskActivityTaskIdInvalid, ActivityTaskId = task };

        var code = TaskActivityAccess(assets.TaskActivities.Group(row.GroupId)!.ActivityId);
        if (code != 0) return new() { Result = code, ActivityTaskId = task };

        RefreshTaskActivities();
        code = TaskActivities.CheckClaim(task, UtcNow);
        if (code != 0) return new() { Result = code, ActivityTaskId = task };

        TaskActivities.Claim([task]);
        var rewards = assets.TaskActivities.Rewards(task);
        DeliverActivityTaskRewards(rewards);
        RefreshActivitySnapshot();

        return new() {
            ActivityTaskId = task, RewardItems = { rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        };
    }

    public SCTaskActivityClaimAllRsp ClaimAllActivityTasks(uint activity)
    {
        using var operation = BeginOperation();
        var code = TaskActivityAccess(activity);
        if (code != 0) return new() { Result = code, ActivityId = activity };

        RefreshTaskActivities();
        var ids = TaskActivities.Claimable(activity, UtcNow);
        if (ids.Count == 0) return new() { Result = (int)EnmTextCode.EnmTextTaskActivityNoClaimableTask, ActivityId = activity };

        TaskActivities.Claim(ids);
        DeliverActivityTaskRewards(ids.SelectMany(assets.TaskActivities.Rewards));
        RefreshActivitySnapshot();
        return new() { ActivityId = activity, ClaimedTaskIds = { ids } };
    }

    private void DeliverActivityTaskRewards(IEnumerable<ItemGrant> rewards)
    {
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeTaskActivity);
        foreach (var message in delivery.Presentation) _changes.Add(message);
    }
}
