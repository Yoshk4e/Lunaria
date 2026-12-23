using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class TaskActivityAssets
{
    private readonly Dictionary<uint, PActivityTaskTable> _tasks;
    private readonly Dictionary<uint, PActivityTaskGroupTable> _groups;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly ActivityAssets _activities;
    public IEnumerable<PActivityTaskGroupTable> Groups => _groups.Values.OrderBy(row => row.Id);
    public IEnumerable<EventRequirement> Requirements =>
        _tasks.Values.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));

    internal TaskActivityAssets(GameData data)
    {
        _activities = data.Activities;
        _tasks = data.PActivityTaskTable.Values.ToDictionary(row => row.Id);
        _groups = data.PActivityTaskGroupTable.Values.ToDictionary(row => row.Id);
        _rewards = _tasks.Values.ToDictionary(row => row.Id, row => RewardStrings.ParseItems(row.Id, row.Reward, data.Items));

        if (_tasks.Values.Any(row => row.NeedCount == 0 || row.NeedCount > uint.MaxValue || !_groups.ContainsKey(row.GroupId))
            || Groups.Any(row => _activities.Get(row.ActivityId)?.Type != ActivityType.Task
                                 || row.ResetDuration > 0 && _activities.Window(row.ActivityId).Start is null)
            || Groups.GroupBy(row => row.ActivityId)
                .Any(group => group.Sum(row => Tasks(row.Id).Count) > (int)EnmSizeLimit.MaxTaskActivityTaskLen))
            throw new ResourceException("Task activities", "Invalid native task/group or missing reset start time");
    }

    public PActivityTaskTable? Task(uint id) => _tasks.GetValueOrDefault(id);
    public PActivityTaskGroupTable? Group(uint id) => _groups.GetValueOrDefault(id);
    public bool HasActivity(uint id) => Groups.Any(row => row.ActivityId == id);

    public IReadOnlyList<PActivityTaskTable> Tasks(uint group) =>
        _tasks.Values.Where(row => row.GroupId == group).OrderBy(row => row.Id).ToArray();

    public IReadOnlyList<ItemGrant> Rewards(uint id) => _tasks[id].RewardAbandon == ActivityTaskRewardMode.DisplayOnly ? [] : _rewards[id];

    public bool GroupOpen(PActivityTaskGroupTable group, DateTimeOffset now) => now >=
                                                                                (_activities.Window(group.ActivityId).Start ??
                                                                                 DateTimeOffset.UnixEpoch).AddMinutes(group.UnlockTimeOffset);

    public long PeriodStart(PActivityTaskGroupTable group, DateTimeOffset now)
    {
        if (group.ResetDuration == 0) return 0;

        var start = _activities.Window(group.ActivityId).Start!.Value.ToUnixTimeSeconds();
        var seconds = checked((long)group.ResetDuration * 24 * 60 * 60);
        return checked(start + Math.Max(0, now.ToUnixTimeSeconds() - start) / seconds * seconds);
    }
}
