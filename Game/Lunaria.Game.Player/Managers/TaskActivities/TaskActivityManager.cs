using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record ActivityTaskState(uint Id, uint Progress, bool Claimed);
public sealed record ActivityTaskDay(long Day, uint ActivePoints);

public sealed record ActivityTaskGroupState(uint Id, long Period)
{
    public IReadOnlyList<ActivityTaskState> Tasks { get; init; } = [];
    public IReadOnlyList<ActivityTaskDay> Days { get; init; } = [];
}

public sealed record TaskActivitySave
{
    public IReadOnlyList<ActivityTaskGroupState> Groups { get; init; } = [];
}

public sealed record TaskActivityContext(
    DateTimeOffset Now,
    Func<uint, bool> ActivityOpen,
    Func<GlobalEventSub, IReadOnlyList<string>, ulong> Progress,
    uint ActivePoints
);

public sealed partial class TaskActivityManager(TaskActivityAssets assets) : TrackedObject
{
    private TaskActivitySave __tracked_state = new();
    [Tracked] private partial TaskActivitySave _state { get; set; }
    public TaskActivitySave Save => _state;

    private ActivityTaskState State(uint id) =>
        _state.Groups.SelectMany(row => row.Tasks).FirstOrDefault(row => row.Id == id) ?? new(id, 0, false);

    private void Store(ActivityTaskGroupState group) => _state = _state with {
        Groups = _state.Groups.Where(row => row.Id != group.Id).Append(group).OrderBy(row => row.Id).ToArray()
    };

    public TaskActivityData TaskData(uint id) => new() {
        ActivityTaskId = id, Progress = State(id).Progress,
        IsFinished = State(id).Progress >= assets.Task(id)!.NeedCount, HasClaimed = State(id).Claimed
    };

    public IReadOnlyList<TaskActivityData> Query(uint activity, DateTimeOffset now) => assets.Groups
        .Where(group => group.ActivityId == activity && assets.GroupOpen(group, now)).SelectMany(group => assets.Tasks(group.Id))
        .Select(row => TaskData(row.Id)).ToArray();

    public IReadOnlyList<uint> Claimable(uint activity, DateTimeOffset now) => Query(activity, now)
        .Where(row => row.IsFinished && !row.HasClaimed && assets.Task(row.ActivityTaskId)!.RewardAbandon == ActivityTaskRewardMode.Grant)
        .Select(row => row.ActivityTaskId).ToArray();

    public bool IsComplete(uint activity) => assets.HasActivity(activity)
                                             && assets.Groups.Where(group => group.ActivityId == activity).All(group =>
                                                 group.ResetDuration == 0
                                                 && assets.Tasks(group.Id).All(task => State(task.Id).Claimed
                                                                                       || task.RewardAbandon ==
                                                                                       ActivityTaskRewardMode.DisplayOnly &&
                                                                                       TaskData(task.Id).IsFinished));

    public int CheckClaim(uint id, DateTimeOffset now) => assets.Task(id) is not {} task || task.RewardAbandon != ActivityTaskRewardMode.Grant
                                                                                         || !assets.GroupOpen(assets.Group(task.GroupId)!,
                                                                                             now) ?
        (int)EnmTextCode.EnmTextTaskActivityTaskIdInvalid :
        State(id).Claimed ?
            (int)EnmTextCode.EnmTextTaskActivityRewardAlreadyClaimed :
            !TaskData(id).IsFinished ?
                (int)EnmTextCode.EnmTextTaskActivityTaskNotFinished :
                0;

    public void Claim(IReadOnlyList<uint> ids)
    {
        var selected = ids.ToHashSet();

        foreach (var group in _state.Groups.Where(group => group.Tasks.Any(row => selected.Contains(row.Id))).ToArray())
            Store(group with { Tasks = group.Tasks.Select(row => selected.Contains(row.Id) ? row with { Claimed = true } : row).ToArray() });
    }

    public void Record(EventRequirement rule, ulong count, TaskActivityContext context)
    {
        var key = UnlockAssets.Key(rule.SubType, rule.Args);

        foreach (var group in assets.Groups.Where(group => context.ActivityOpen(group.ActivityId) && assets.GroupOpen(group, context.Now)))
        {
            var saved = _state.Groups.FirstOrDefault(row => row.Id == group.Id);
            if (saved is null || saved.Period != assets.PeriodStart(group, context.Now)) continue;

            var selected = assets.Tasks(group.Id).Where(row => UnlockAssets.Key(row.SubType, row.Args) == key
                                                               && row.SubType is not (GlobalEventSub.PlayerLoginDays
                                                                   or GlobalEventSub.DailyMissionActivePoint)).ToDictionary(row => row.Id);

            var next = saved.Tasks.Select(row =>
                selected.TryGetValue(row.Id, out var task) ?
                    row with { Progress = checked((uint)(row.Progress + Math.Min(count, task.NeedCount - row.Progress))) } :
                    row).ToArray();
            if (!saved.Tasks.SequenceEqual(next)) Store(saved with { Tasks = next });
        }
    }

    public void Load(TaskActivitySave state)
    {
        if (state.Groups.Select(row => row.Id).Distinct().Count() != state.Groups.Count || state.Groups.Any(InvalidGroup))
            throw new InvalidDataException("Invalid saved activity tasks or periods");

        _state = state;
        AcceptLoadedState();
    }

    private bool InvalidGroup(ActivityTaskGroupState state)
    {
        if (assets.Group(state.Id) is not {} group || state.Period < 0 ||
            state.Tasks.Select(row => row.Id).Distinct().Count() != state.Tasks.Count)
            return true;

        if (assets.PeriodStart(group, DateTimeOffset.FromUnixTimeSeconds(state.Period)) != state.Period
            || state.Tasks.Any(row => assets.Task(row.Id) is not {} task || task.GroupId != state.Id || row.Progress > task.NeedCount
                                      || row.Claimed && (row.Progress < task.NeedCount || task.RewardAbandon != ActivityTaskRewardMode.Grant)))
            return true;

        return (ulong)state.Days.Count > (ulong)group.ResetDuration + 1 || group.ResetDuration == 0 && state.Days.Count > 0
                                                                        || state.Days.Select(row => row.Day).Distinct().Count() !=
                                                                        state.Days.Count
                                                                        || state.Days.Any(row =>
                                                                            row.Day != GameDay
                                                                                .Start(DateTimeOffset.FromUnixTimeSeconds(row.Day))
                                                                                .ToUnixTimeSeconds()
                                                                            || row.Day < GameDay
                                                                                .Start(DateTimeOffset.FromUnixTimeSeconds(state.Period))
                                                                                .ToUnixTimeSeconds()
                                                                            || row.Day >= state.Period +
                                                                            (long)group.ResetDuration * 24 * 60 * 60);
    }
}
