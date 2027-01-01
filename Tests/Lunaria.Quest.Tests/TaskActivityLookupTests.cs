using System.Text.Json;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class TaskActivityLookupTests(QuestGameplayFixture fixture)
{
    private const uint PermanentActivity = 1002;
    private const uint ResetActivity = 1021;
    private readonly PActivityTaskGroupTable[] _groups = ReadTable<PActivityTaskGroupTable>(fixture.AssetsPath, "P_ActivityTaskGroupTable");
    private readonly PActivityTaskTable[] _tasks = ReadTable<PActivityTaskTable>(fixture.AssetsPath, "P_ActivityTaskTable");
    private TaskActivityAssets Assets => fixture.Data.TaskActivities;

    private static T[] ReadTable<T>(string assetsPath, string name) =>
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, T>>>(
            File.ReadAllText(Path.Combine(assetsPath, "tables", name + ".json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })![name].Values.ToArray();

    [Fact]
    public void GroupCatalogKeepsItsSortedRows()
    {
        Assert.NotEmpty(_groups);
        Assert.Equal(_groups.OrderBy(row => row.Id).Select(row => row.Id), Assets.Groups.Select(row => row.Id));
        Assert.All(Assets.Groups, row => Assert.Same(row, Assets.Group(row.Id)));
    }

    [Fact]
    public void ActivityIndexKeepsGroupOrder()
    {
        foreach (var activity in _groups.Select(row => row.ActivityId).Distinct())
        {
            var expected = _groups.Where(row => row.ActivityId == activity).OrderBy(row => row.Id).Select(row => row.Id);

            Assert.True(Assets.HasActivity(activity));
            Assert.Equal(expected, Assets.GroupsForActivity(activity).Select(row => row.Id));
        }
    }

    [Fact]
    public void TaskIndexKeepsGroupMembershipAndOrder()
    {
        Assert.NotEmpty(_tasks);
        foreach (var group in _groups)
        {
            var expected = _tasks.Where(row => row.GroupId == group.Id).OrderBy(row => row.Id).Select(row => row.Id);

            Assert.Equal(expected, Assets.Tasks(group.Id).Select(row => row.Id));
            Assert.All(Assets.Tasks(group.Id), row => Assert.Same(row, Assets.Task(row.Id)));
        }
    }

    [Fact]
    public void CatalogListsAreCachedAndReadOnly()
    {
        var group = Assets.Groups.First(row => Assets.Tasks(row.Id).Count > 0);
        var groups = Assets.GroupsForActivity(group.ActivityId);
        var tasks = Assets.Tasks(group.Id);

        Assert.Same(Assets.Groups, Assets.Groups);
        Assert.Same(groups, Assets.GroupsForActivity(group.ActivityId));
        Assert.Same(tasks, Assets.Tasks(group.Id));
        Assert.Throws<NotSupportedException>(() => ((IList<PActivityTaskGroupTable>)Assets.Groups).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PActivityTaskGroupTable>)groups).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PActivityTaskTable>)tasks).Clear());
    }

    [Fact]
    public void MissingActivitiesAndGroupsStayEmpty()
    {
        var manager = new TaskActivityManager(Assets);

        Assert.False(Assets.HasActivity(uint.MaxValue));
        Assert.Empty(Assets.GroupsForActivity(uint.MaxValue));
        Assert.Empty(Assets.Tasks(uint.MaxValue));
        Assert.Empty(manager.Query(uint.MaxValue, DateTimeOffset.UnixEpoch));
        Assert.False(manager.IsComplete(uint.MaxValue));
    }

    [Fact]
    public void QueriesKeepGroupThenTaskOrdering()
    {
        var manager = new TaskActivityManager(Assets);
        var now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

        foreach (var activity in _groups.Select(row => row.ActivityId).Distinct())
        {
            var expected = _groups.Where(row => row.ActivityId == activity && Assets.GroupOpen(row, now)).OrderBy(row => row.Id)
                .SelectMany(group => _tasks.Where(row => row.GroupId == group.Id).OrderBy(row => row.Id)).Select(row => row.Id);

            Assert.Equal(expected, manager.Query(activity, now).Select(row => row.ActivityTaskId));
        }
    }

    [Fact]
    public void QueriesUseCurrentOpeningTime()
    {
        var manager = new TaskActivityManager(Assets);
        var start = fixture.Data.Activities.Window(ResetActivity).Start!.Value;

        Assert.Empty(manager.Query(ResetActivity, start.AddTicks(-1)));
        Assert.NotEmpty(manager.Query(ResetActivity, start));
    }

    [Fact]
    public void ClaimEligibilityUsesCurrentProgress()
    {
        var manager = new TaskActivityManager(Assets);
        ulong progress = 0;
        var context = new TaskActivityContext(DateTimeOffset.UnixEpoch, id => id == PermanentActivity, (_, _) => progress, 0);
        manager.Refresh(context);

        Assert.Empty(manager.Claimable(PermanentActivity, context.Now));
        Assert.False(manager.IsComplete(PermanentActivity));
        progress = ulong.MaxValue;
        manager.Refresh(context);
        var claimable = manager.Claimable(PermanentActivity, context.Now);
        Assert.NotEmpty(claimable);
        manager.Claim(claimable);

        Assert.Empty(manager.Claimable(PermanentActivity, context.Now));
        Assert.True(manager.IsComplete(PermanentActivity));
    }

    [Fact]
    public void PeriodResetUsesCurrentTime()
    {
        var manager = new TaskActivityManager(Assets);
        var group = Assert.Single(Assets.GroupsForActivity(ResetActivity));
        var tasks = Assets.Tasks(group.Id);
        var task = tasks.First(row => row.SubType is not (GlobalEventSub.PlayerLoginDays or GlobalEventSub.DailyMissionActivePoint)
                                      && row.RewardAbandon == ActivityTaskRewardMode.Grant);
        var start = fixture.Data.Activities.Window(ResetActivity).Start!.Value;
        var context = new TaskActivityContext(start.AddHours(1), id => id == ResetActivity, (_, _) => 0, 0);
        manager.Refresh(context);
        manager.Record(new(task.SubType, task.NeedCount, task.Args), task.NeedCount, context);
        Assert.Contains(task.Id, manager.Claimable(ResetActivity, context.Now));
        manager.Claim([task.Id]);
        var next = context with { Now = start.AddDays(group.ResetDuration) };

        Assert.Contains(ResetActivity, manager.Refresh(next));
        var state = Assert.Single(manager.Save.Groups).Tasks.Single(row => row.Id == task.Id);
        Assert.Equal(0u, state.Progress);
        Assert.False(state.Claimed);
        Assert.DoesNotContain(task.Id, manager.Claimable(ResetActivity, next.Now));
        Assert.Same(tasks, Assets.Tasks(group.Id));
    }
}
