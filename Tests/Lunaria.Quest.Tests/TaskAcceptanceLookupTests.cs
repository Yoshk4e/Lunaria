using System.Text.Json;
using Google.Protobuf;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class TaskAcceptanceLookupTests(QuestGameplayFixture fixture)
{
    private const uint SharedClientCondition = 1808071;
    private readonly PTaskAcceptTable[] _rules = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, PTaskAcceptTable>>>(
        File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_TaskAcceptTable.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!["P_TaskAcceptTable"].Values.ToArray();
    private TaskAcceptanceAssets Assets => fixture.Data.TaskAcceptance;

    [Fact]
    public void CatalogKeepsTaskTypeThenTaskIdOrder()
    {
        Assert.NotEmpty(_rules);
        Assert.Equal(_rules.OrderBy(row => row.TaskType).ThenBy(row => row.TaskId).Select(row => row.Id), Assets.All.Select(row => row.Id));
        Assert.All(Assets.All, row => Assert.Same(row, Assets.Get(row.TaskType, row.TaskId)));
    }

    [Fact]
    public void ConditionIndexKeepsMembershipAndOrder()
    {
        var conditions = _rules.SelectMany(row => row.AcceptConditionIdList).Concat(_rules.Select(row => row.UnlockConditionId))
            .Append(uint.MaxValue).Distinct();

        foreach (var condition in conditions)
        {
            var expected = _rules.Where(row => row.AcceptConditionIdList.Contains(condition))
                .OrderBy(row => row.TaskType).ThenBy(row => row.TaskId).Select(row => row.Id);
            Assert.Equal(expected, Assets.TasksForCondition(condition).Select(row => row.Id));
        }
    }

    [Fact]
    public void RuleListsAreCachedAndReadOnly()
    {
        var related = Assets.TasksForCondition(SharedClientCondition);

        Assert.Equal(2, related.Count);
        Assert.Same(Assets.All, Assets.All);
        Assert.Same(related, Assets.TasksForCondition(SharedClientCondition));
        Assert.Throws<NotSupportedException>(() => ((IList<PTaskAcceptTable>)Assets.All).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PTaskAcceptTable>)related).Clear());
    }

    [Fact]
    public void SharedReportsOnlyUpdateRelatedPendingTasks()
    {
        var manager = new TaskManager(fixture.Data);
        var related = Assets.TasksForCondition(SharedClientCondition);
        var unrelated = Assets.All.First(row => !row.AcceptConditionIdList.Contains(SharedClientCondition));
        manager.LoadAcceptance(related.Append(unrelated)
            .Select(row => new PendingTaskAcceptance(row.TaskType, row.TaskId, [])).ToArray());
        var notifications = new List<IMessage>();

        Assert.Equal(0, manager.ReportAcceptanceCondition(SharedClientCondition, notifications));

        var updates = notifications.OfType<SCTaskAcceptInfoNtf>().ToArray();
        Assert.Equal(related.Select(row => row.TaskId), updates.SelectMany(update => update.TaskAcceptInfos).Select(row => row.TaskId));
        Assert.All(updates, update => Assert.Equal(ETaskAcceptInfoNtfType.CondUpdate, update.Type));
        Assert.All(manager.PendingAcceptance.Where(row => related.Any(rule => rule.TaskType == row.TaskType && rule.TaskId == row.TaskId)),
            row => Assert.Equal([SharedClientCondition], row.FinishedConditions));
        Assert.Empty(manager.PendingAcceptance.Single(row => row.TaskType == unrelated.TaskType && row.TaskId == unrelated.TaskId).FinishedConditions);
        notifications.Clear();

        Assert.Equal(0, manager.ReportAcceptanceCondition(SharedClientCondition, notifications));
        Assert.Empty(notifications);
    }

    [Fact]
    public void ReportsUseCurrentPendingAcceptance()
    {
        var manager = new TaskManager(fixture.Data);
        var related = Assets.TasksForCondition(SharedClientCondition).First();
        var notifications = new List<IMessage>();

        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptCondNotInUnlockedTask,
            manager.ReportAcceptanceCondition(SharedClientCondition, notifications));
        manager.LoadAcceptance([new(related.TaskType, related.TaskId, [])]);
        Assert.Equal(0, manager.ReportAcceptanceCondition(SharedClientCondition, notifications));
        Assert.Single(notifications);
        manager.LoadAcceptance([]);
        notifications.Clear();

        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptCondNotInUnlockedTask,
            manager.ReportAcceptanceCondition(SharedClientCondition, notifications));
        Assert.Empty(notifications);
    }

    [Fact]
    public void FinishedTasksKeepTheirReportResult()
    {
        var manager = new TaskManager(fixture.Data);
        manager.Load([], Assets.TasksForCondition(SharedClientCondition).Select(row => (row.TaskType, row.TaskId)));
        var notifications = new List<IMessage>();

        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptCondAllTasksAccepted,
            manager.ReportAcceptanceCondition(SharedClientCondition, notifications));
        Assert.Empty(notifications);
    }

    [Fact]
    public void ReportsKeepConditionValidation()
    {
        var manager = new TaskManager(fixture.Data);
        var serverCondition = Assets.All.SelectMany(row => row.AcceptConditionIdList).First(id => !Assets.ClientReport(id));
        var notifications = new List<IMessage>();

        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptCondNotFound, manager.ReportAcceptanceCondition(uint.MaxValue, notifications));
        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptCondNotClientType, manager.ReportAcceptanceCondition(serverCondition, notifications));
        Assert.Empty(notifications);
    }

    [Fact]
    public void UnlockChecksUseCurrentConditions()
    {
        var manager = new TaskManager(fixture.Data);
        var rule = Assets.All.First(row => row.UnlockConditionId != 0);
        var finished = new HashSet<uint>();
        manager.RefreshAcceptance(condition => finished.Contains(condition.Id), autoAccept: false);

        Assert.DoesNotContain(manager.PendingAcceptance, row => row.TaskType == rule.TaskType && row.TaskId == rule.TaskId);
        finished.Add(rule.UnlockConditionId);
        manager.RefreshAcceptance(condition => finished.Contains(condition.Id), autoAccept: false);

        Assert.Contains(manager.PendingAcceptance, row => row.TaskType == rule.TaskType && row.TaskId == rule.TaskId);
    }
}
