using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record ActivityContext(uint Level, Func<uint, bool> TaskFinished, Func<uint, bool> FeatureUnlocked, DateTimeOffset Now);

public sealed partial class ActivityManager(ActivityAssets assets) : TrackedObject
{
    private readonly TrackedSet<uint> __tracked_earlyUnlocks = [];
    [Tracked]
    private partial TrackedSet<uint> _earlyUnlocks { get; }
    public IReadOnlyList<uint> EarlyUnlocks => _earlyUnlocks.Order().ToArray();

    public void Load(IEnumerable<uint> ids)
    {
        _earlyUnlocks.Clear();
        foreach (var id in ids)
            if (assets.Get(id) is { PreUnlockOrNot: not 0 }) _earlyUnlocks.Add(id);
        AcceptLoadedState();
    }

    public bool IsOpen(uint id, ActivityContext context) => assets.Get(id) is { Invalid: 0 } row
        && assets.Window(id).Contains(context.Now) && context.Level >= row.LevelLock
        && (row.FeatureLock == 0 || context.FeatureUnlocked(row.FeatureLock))
        && (row.TaskLock.All(context.TaskFinished) || _earlyUnlocks.Contains(id));

    private bool CanEarlyUnlock(PNewActivityTable row, ActivityContext context) => row.PreUnlockOrNot != 0
        && assets.Window(row.Id).Contains(context.Now)
        && row.TaskPreUnlock != 0 && context.TaskFinished(row.TaskPreUnlock) && context.Level >= row.LevelLock
        && (row.FeatureLock == 0 || context.FeatureUnlocked(row.FeatureLock));

    public bool IsUnlockable(uint id, ActivityContext context) => assets.Get(id) is { Invalid: 0 } row
        && !IsOpen(id, context) && CanEarlyUnlock(row, context);

    public int AccessCode(uint id, ActivityContext context)
    {
        if (assets.Get(id) is not { } row) return (int)EnmTextCode.EnmTextActivityIdInvalid;
        if (row.Invalid != 0) return (int)EnmTextCode.EnmTextActivityClosedByGm;
        if (!assets.Window(id).Contains(context.Now)) return (int)EnmTextCode.EnmTextActivityNotOpenTime;
        return IsOpen(id, context) ? 0 : (int)EnmTextCode.EnmTextActivityNotUnlockable;
    }

    public SCActivityUnlockRes Unlock(uint id, ActivityContext context)
    {
        var response = new SCActivityUnlockRes { ActivityId = id, Result = AccessCode(id, context) };
        if (response.Result == (int)EnmTextCode.EnmTextActivityNotUnlockable && assets.Get(id) is { } row && CanEarlyUnlock(row, context))
        {
            _earlyUnlocks.Add(id);
            response.Result = 0;
        }
        return response;
    }

    public ActivityList Query(ActivityContext context, Func<uint, bool> completed)
    {
        var list = new ActivityList();
        foreach (var row in assets.All.Where(row => row.Invalid == 0 && context.Level >= row.ShowLock))
        {
            var open = IsOpen(row.Id, context);
            if (!open && row.LockDisplay == 0) continue;
            var state = open ? completed(row.Id) ? EnmActivityState.Completed : EnmActivityState.Running
                : CanEarlyUnlock(row, context) ? EnmActivityState.Unlockable : EnmActivityState.Locked;
            if (assets.Window(row.Id).End is { } end && context.Now >= end) state = EnmActivityState.Ended;
            list.ActivityInfos.Add(ToProto(row, state));
        }
        return list;
    }

    private ActivityInfo ToProto(PNewActivityTable row, EnmActivityState state) => new() {
        ActivityId = row.Id, ActivityType = (uint)row.Type,
        StartTime = assets.Window(row.Id).Start is { } start ? checked((ulong)start.ToUnixTimeSeconds()) : 0,
        EndTime = assets.Window(row.Id).End is { } end ? checked((ulong)end.ToUnixTimeSeconds()) : 0,
        State = state, SortId = row.SortId, ShowLevel = row.ShowLock, OpenLevel = row.LevelLock,
        OpenRequiredTasks = { row.TaskLock.Select(Task) }, RecommendTask = OptionalTask(row.TaskRecommend),
        CanEarlyUnlock = row.PreUnlockOrNot != 0, EarlyRequiredTask = OptionalTask(row.TaskPreUnlock),
        PreviewRewards = { assets.Preview(row.Id).Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) },
        DisplayCurrencies = { assets.Currencies(row.Id).Select(item => new DisplayCurrency { CurrencyId = item.ItemId, ShowAdd = item.Count }) },
        ShowPermanentInLimitedTab = row.ShowUnlimitedActivityInLimitedTab, LockDisplay = row.LockDisplay, FeatureLock = row.FeatureLock
    };

    // The client reads the fields of both optional tasks without checking that they are present.
    private static TaskIdType OptionalTask(uint id) => id == 0 ? new() : Task(id);

    private static TaskIdType Task(uint id) => new() { TaskId = id, TaskType = TaskAssets.QuestMain };
}
