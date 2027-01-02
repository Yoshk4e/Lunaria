using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Lunaria.Tests.Support;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class TaskServerTargetTests(BundledGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;

    private IEnumerable<PTaskActionsTyped> Actions(ServerTarget target, string name = "QuestMain", uint type = TaskAssets.QuestMain)
    {
        var steps = fixture.Rows("P_TaskSteps_" + name).ToDictionary(s => s.GetProperty("id").GetUInt64());
        return fixture.Rows("P_TasksList_" + name)
            .SelectMany(t => t.GetProperty("steps").EnumerateArray().Select(s => s.GetUInt64()))
            .SelectMany(s => steps[s].GetProperty("actions").EnumerateArray().Select(a => a.GetUInt64()))
            .Distinct().Select(id => Assets.Tasks.Action(type, id)!)
            .Where(a => a.ServerTargetType == (int)target);
    }

    private void AtAction(Player player, PTaskActionsTyped action,
        params (uint Type, uint Task)[] finished)
    {
        var step = Assets.Tasks.StepOfAction(action.TaskType, action.Id);
        var task = Assets.Tasks.TaskOfStep(action.TaskType, step);
        Assert.NotEqual(0u, task);
        player.Tasks.Load([(action.TaskType, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], finished);
    }

    private static void Completed(Player player, PTaskActionsTyped action)
    {
        var report = player.ReportTaskAction(action.TaskType, action.Id, uint.MaxValue);
        Assert.Equal(0, report.Code);
        Assert.True(report.Outcome!.Progress.Recorded, $"Action {action.Id} did not settle");
        Assert.Equal(player.Tasks.Maximum(action.TaskType, action.Id), report.Outcome.Progress.Progress);
    }

    [Theory]
    [InlineData(ServerTarget.ArriveMap, 13)]
    [InlineData(ServerTarget.TeamLevel, 7)]
    [InlineData(ServerTarget.CompleteCaseStage, 31)]
    [InlineData(ServerTarget.CompleteTask, 219)]
    [InlineData(ServerTarget.OwnItem, 3)]
    [InlineData(ServerTarget.CompleteDungeon, 6)]
    public void EveryWorldFactTarget_RejectsClientClaimsUntilNamedConditionHolds(ServerTarget target, int expected)
    {
        var actions = Actions(target).ToArray();
        Assert.Equal(expected, actions.Length);
        foreach (var action in actions)
        {
            var player = new Player(1, Assets);
            AtAction(player, action);
            Assert.True(TargetParameter.TryId(action.ServerParam1, out var id));
            var before = player.Tasks.ToPlayerTaskData();
            Assert.Equal(0, player.ReportTaskAction(action.TaskType, action.Id, uint.MaxValue).Code);
            Assert.Equal(before, player.Tasks.ToPlayerTaskData());
            switch (target)
            {
                case ServerTarget.ArriveMap:
                    Assert.Equal(0, player.Map.BeginEnter(id, 0).Code);
                    player.ReportTaskAction(action.TaskType, action.Id, 1);
                    Assert.Equal(before, player.Tasks.ToPlayerTaskData());
                    Assert.Equal(0, player.Map.FinishEnter());
                    break;
                case ServerTarget.TeamLevel:
                    player.Progress.Load((uint)id - 1, 0, 0, 0, DateTimeOffset.UtcNow);
                    player.ReportTaskAction(action.TaskType, action.Id, 1);
                    Assert.Equal(before, player.Tasks.ToPlayerTaskData());
                    player.Progress.Load((uint)id, 0, 0, 0, DateTimeOffset.UtcNow);
                    break;
                case ServerTarget.CompleteCaseStage:
                    var stage = Assets.Cases.Stage(id)!;
                    var clues = Assets.Cases.StageClues(id);
                    if (clues.Count != 0)
                    {
                        player.Cases.OpenCase(stage.CaseId, player.UtcNow);
                        foreach (var clue in clues) Assert.True(player.Cases.GiveClue(clue, player.UtcNow));
                        player.ReportTaskAction(action.TaskType, action.Id, 1);
                        Assert.Equal(before, player.Tasks.ToPlayerTaskData());
                    }
                    player.Cases.Load([new() { CaseId = stage.CaseId, Path = [checked((uint)stage.Id)] }]);
                    break;
                case ServerTarget.CompleteTask:
                    var type = TargetParameter.TryCount(action.ServerParam2, out var configured) && configured != 0
                        ? configured : TaskAssets.QuestMain;
                    player.Tasks.StartTask(type, (uint)id);
                    Assert.False(player.ReportTaskAction(action.TaskType, action.Id, 1).Outcome!.Progress.Recorded);
                    if (!Assets.Tasks.TaskExists(type, (uint)id) ||
                        type == action.TaskType && id == Assets.Tasks.TaskOfAction(action.TaskType, action.Id))
                    {
                        // An unknown task or the active task itself cannot be in the finished set.
                        AtAction(player, action, (type, (uint)id));
                        Assert.False(player.Tasks.IsFinished(type, (uint)id));
                        Assert.False(player.ReportTaskAction(action.TaskType, action.Id, 1).Outcome!.Progress.Recorded);
                        continue;
                    }
                    AtAction(player, action, (type, (uint)id));
                    break;
                case ServerTarget.OwnItem:
                    player.GrantRewards([new ItemGrant((uint)id, 1)], EnmItemReason.EnmItemChangeNormal);
                    Assert.Equal(1ul, player.OwnedItemCount((uint)id));
                    if (TargetParameter.TryCount(action.ServerParam2, out var template))
                    {
                        Assert.False(player.ReportTaskAction(action.TaskType, action.Id, 1).Outcome!.Progress.Recorded);
                        player.Collections.LoadGathered([template]);
                    }
                    break;
                case ServerTarget.CompleteDungeon:
                    player.Dungeons.Load([(id, 1u)], [], [], null, [], [], DateTimeOffset.UtcNow);
                    break;
            }
            Completed(player, action);
        }
    }

    [Theory]
    [InlineData(ServerTarget.GiveItems, 37)]
    [InlineData(ServerTarget.OpenCase, 25)]
    [InlineData(ServerTarget.GiveClue, 179)]
    [InlineData(ServerTarget.StartTask, 191)]
    [InlineData(ServerTarget.SetSavepoint, 5)]
    public void StoryCommands_RunOnceAndRespectClientActivation(ServerTarget target, int expected)
    {
        var actions = Actions(target).ToArray();
        Assert.Equal(expected, actions.Length);
        foreach (var action in actions)
        {
            var player = new Player(1, Assets);
            AtAction(player, action);
            var settled = player.SettleServerTargets().SelectMany(outcome => outcome.Progress.SettledActions);
            if (action.TargetType == 0)
                Assert.Contains(settled, row => row.ActionId == action.Id);
            else
            {
                Assert.DoesNotContain(settled, row => row.ActionId == action.Id);
                Assert.False(player.Tasks.HasAppliedEffect(action.TaskType, action.Id));
                Completed(player, action);
            }
            Assert.True(player.Tasks.HasAppliedEffect(action.TaskType, action.Id));
            if (target == ServerTarget.OpenCase)
            {
                TargetParameter.TryId(action.ServerParam1, out var caseId);
                Assert.True(player.Cases.IsProcessing((uint)caseId));
            }
            if (target == ServerTarget.GiveClue)
            {
                Assert.True(TargetParameter.TryIds(action.ServerParam1, out var clues));
                foreach (var clue in clues)
                    Assert.Contains(clue, player.Cases.States[Assets.Cases.Clue(clue)!.CaseId].Clues.Keys);
            }
            if (target == ServerTarget.SetSavepoint)
                Assert.Equal(ulong.Parse(action.ServerParam2), player.Map.Savepoint);

            var inventory = player.InventoryItems().ToArray();
            var wallet = player.Wallet.All().ToArray();
            var characters = player.Characters.All.ToArray();
            var cases = player.Cases.ToCaseData();
            var finished = player.Tasks.IsFinished(action.TaskType, Assets.Tasks.TaskOfAction(action.TaskType, action.Id));
            // Rewind an active step. A completed task keeps its completion record on replay.
            if (!finished)
            {
                var effects = player.Tasks.AppliedEffects.ToArray();
                AtAction(player, action);
                player.Tasks.LoadAppliedEffects(effects);
            }
            var replay = player.ReportTaskAction(action.TaskType, action.Id, 1);
            Assert.Equal(0, replay.Code);
            Assert.Equal(!finished, replay.Outcome!.Progress.Recorded);
            Assert.False(replay.Outcome.Delivery.HasChanges);
            Assert.False(replay.Outcome.ActionDelivery.HasChanges);
            Assert.Empty(replay.Outcome.ServerNotifications);
            Assert.Equal(inventory, player.InventoryItems());
            Assert.Equal(wallet, player.Wallet.All());
            Assert.Equal(characters, player.Characters.All);
            Assert.Equal(cases, player.Cases.ToCaseData());
        }
    }

    [Fact]
    public void EveryTakeItemCommand_RetriesMissingCostsAndChargesOnlyOnce()
    {
        var actions = Actions(ServerTarget.TakeItems).ToArray();
        Assert.Equal(3, actions.Length);
        foreach (var action in actions)
        {
            var player = new Player(1, Assets);
            AtAction(player, action);
            Assert.True(TargetParameter.TryItems(action.ServerParam1, out var costs));
            foreach (var cost in costs.Skip(1)) player.Bag.Add(cost.ItemId, cost.Count * 2);
            var before = player.InventoryItems().ToArray();
            Assert.False(player.ReportTaskAction(action.TaskType, action.Id, 1).Outcome!.Progress.Recorded);
            Assert.Equal(before, player.InventoryItems());
            Assert.False(player.Tasks.HasAppliedEffect(action.TaskType, action.Id));
            player.Bag.Add(costs[0].ItemId, costs[0].Count * 2);
            Assert.Contains(player.SettleServerTargets(), o => o.Progress.SettledActions.Any(a => a.ActionId == action.Id));
            Assert.All(costs, c => Assert.Equal(c.Count, player.Bag.CountOf(c.ItemId)));
            var effects = player.Tasks.AppliedEffects.ToArray();
            AtAction(player, action);
            player.Tasks.LoadAppliedEffects(effects);
            Completed(player, action);
            Assert.All(costs, c => Assert.Equal(c.Count, player.Bag.CountOf(c.ItemId)));
        }
    }

    [Theory]
    [InlineData(ServerTarget.BuyItem, 7)]
    [InlineData(ServerTarget.CompleteBattle, 1)]
    public void EveryEventTarget_OnlyCountsMatchingEventsWhileActive(ServerTarget target, int expected)
    {
        var actions = Actions(target).ToArray();
        Assert.Equal(expected, actions.Length);
        foreach (var action in actions)
        {
            var player = new Player(1, Assets);
            TargetParameter.TryId(action.ServerParam1, out var id);
            player.RecordTaskEvent(target, id);
            AtAction(player, action);
            Assert.Empty(player.SettleServerTargets());
            Assert.False(player.ReportTaskAction(action.TaskType, action.Id, uint.MaxValue).Outcome!.Progress.Recorded);
            player.RecordTaskEvent(target, id, 0);
            if (target == ServerTarget.BuyItem) player.RecordTaskEvent(target, id + 1);
            Assert.Empty(player.SettleServerTargets());
            player.RecordTaskEvent(target, id == 0 ? 123u : id, uint.MaxValue);
            var settled = player.SettleServerTargets();
            Assert.Contains(settled, o => o.Progress.SettledActions.Any(a => a.ActionId == action.Id && a.Progress == 1));
            player.RecordTaskEvent(target, id);
            Assert.Empty(player.SettleServerTargets());
        }
    }

    [Fact]
    public void EveryClockTarget_SettlesAtItsMinuteOrWhenCrossedIncludingMidnight()
    {
        var actions = Actions(ServerTarget.ReachGameTime).ToArray();
        Assert.Equal(19, actions.Length);
        foreach (var action in actions)
        {
            Assert.True(TargetParameter.TryCount(action.ServerParam1, out var minute));
            var player = new Player(1, Assets);
            player.LoadGameTime((minute + 1438) % 1440);
            AtAction(player, action);
            Assert.False(player.ReportTaskAction(action.TaskType, action.Id, uint.MaxValue).Outcome!.Progress.Recorded);
            player.AdvanceGameTime(0);
            player.AdvanceGameTime(1);
            Assert.Empty(player.SettleServerTargets());
            player.AdvanceGameTime(2);
            Assert.Contains(player.SettleServerTargets(), o => o.Progress.SettledActions.Any(a => a.ActionId == action.Id));
            // Step 11020054 sets the clock to 20:00 when its objective completes.
            Assert.Equal(action.Id == 1102005400 ? 1200u : (minute + 1) % 1440, player.GameTimeMinutes);
            Assert.Empty(player.SettleServerTargets());
            AtAction(player, action);
            player.LoadGameTime(minute);
            Completed(player, action);
        }
    }
}

[Collection(AssetsCollection.Name)]
public sealed class AdditionalTaskTargetTests(TestAssets fixture)
{
    [Fact]
    public void HouseTarget_RequiresOwnership()
    {
        var player = new Player(1, fixture.Data);
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.QuestMain, 990101));
        Assert.False(player.ReportTaskAction(TaskAssets.QuestMain, 99010100, 1).Outcome!.Progress.Recorded);
        player.Houses.MarkBought(100100201, player.UtcNow);
        Assert.True(player.ReportTaskAction(TaskAssets.QuestMain, 99010100, 1).Outcome!.Progress.TaskCompleted);
    }

    [Fact]
    public void WantedEventTarget_RequiresThatEventInTheCurrentRun()
    {
        var player = new Player(1, fixture.Data);
        const uint task = 990102;
        bool Report() => player.ReportTaskAction(TaskAssets.Wanted, 99010200, 1).Outcome!.Progress.Recorded;
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.Wanted, task));
        Assert.False(Report());
        player.Wanted.Enter(10101, [TestAssets.CharacterId]);
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { History = [uint.MaxValue] });
        Assert.False(Report());
        var completed = run.Current.EventId == 8
            ? run with { Current = run.Current with { EventDone = true } }
            : run with { History = [8] };
        player.Wanted.Load([], completed);
        Assert.True(Report());
        player.Wanted.Leave();
        player.Tasks.ResetTask(TaskAssets.Wanted, task);
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.Wanted, task));
        Assert.False(Report());
    }
}
