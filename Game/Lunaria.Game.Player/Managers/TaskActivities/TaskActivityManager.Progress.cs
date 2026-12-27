using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed partial class TaskActivityManager
{
    public IReadOnlyList<uint> Refresh(TaskActivityContext context, ISet<uint>? dailyResets = null)
    {
        var resets = new HashSet<uint>();

        foreach (var group in assets.Groups.Where(group => context.ActivityOpen(group.ActivityId) && assets.GroupOpen(group, context.Now)))
        {
            var previous = _state.Groups.FirstOrDefault(row => row.Id == group.Id);
            var period = assets.PeriodStart(group, context.Now);
            if (previous is not null && period < previous.Period) continue;

            var saved = previous is not null && period == previous.Period ? previous : new ActivityTaskGroupState(group.Id, period);
            if (previous is not null && previous.Period != period)
            {
                resets.Add(group.ActivityId);
                if (group.ResetDuration == 1) dailyResets?.Add(group.ActivityId);
            }
            var days = CurrentDays(group, saved, context);

            var next = assets.Tasks(group.Id).Select(task => {
                var state = saved.Tasks.FirstOrDefault(row => row.Id == task.Id) ?? new(task.Id, 0, false);
                var progress = group.ResetDuration == 0 ? context.Progress(task.SubType, task.Args) : PeriodProgress(task, state, days);
                return state with { Progress = checked((uint)Math.Max(state.Progress, Math.Min(task.NeedCount, progress))) };
            }).ToArray();

            if (previous is null || !previous.Tasks.SequenceEqual(next) || !previous.Days.SequenceEqual(days) || previous.Period != period)
                Store(saved with { Tasks = next, Days = days });
        }
        return resets.Order().ToArray();
    }

    private static IReadOnlyList<ActivityTaskDay> CurrentDays(
        PActivityTaskGroupTable group,
        ActivityTaskGroupState saved,
        TaskActivityContext context
    )
    {
        if (group.ResetDuration == 0) return [];

        var day = GameDay.Start(context.Now).ToUnixTimeSeconds();
        var points = Math.Max(context.ActivePoints, saved.Days.FirstOrDefault(row => row.Day == day)?.ActivePoints ?? 0);
        return saved.Days.Where(row => row.Day != day).Append(new(day, points)).OrderBy(row => row.Day).ToArray();
    }

    private static ulong PeriodProgress(PActivityTaskTable task, ActivityTaskState state, IReadOnlyList<ActivityTaskDay> days) =>
        task.SubType switch {
            GlobalEventSub.PlayerLoginDays => checked((ulong)days.Count),
            GlobalEventSub.DailyMissionActivePoint => checked((ulong)days.Count(day =>
                day.ActivePoints >= UnlockAssets.FirstNumericArg(new(task.SubType, task.NeedCount, task.Args)))),
            _ => state.Progress
        };
}
