using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestMigrationTests(QuestGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;

    private Player AtAction(ulong id, uint type = TaskAssets.QuestMain, TimeProvider? clock = null)
    {
        var step = Assets.Tasks.StepOfAction(type, id);
        var task = Assets.Tasks.TaskOfStep(type, step);
        Assert.NotEqual(0u, task);
        var player = new Player(1, Assets, clock);
        player.Tasks.Load([(type, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        return player;
    }

    [Fact]
    public void ActiveSnapshotStartsTheClientQuest()
    {
        var player = AtAction(1100100100);
        Assert.True(player.Tasks.ToPlayerTaskData().ProcessingTasks.Single().IsActivated);
    }

    [Fact]
    public void InactiveQuestRejectsActionReports()
    {
        var player = new Player(1, Assets);
        var task = player.Tasks.StartTask(TaskAssets.QuestMain, 99962)!;
        Assert.False(task.IsActivated);
        var action = Assets.Tasks.Actions(TaskAssets.QuestMain, task.CurrentStep.StepId).First();
        Assert.Equal((int)EnmTextCode.EnmTextTaskNotActivated, player.ReportTaskAction(TaskAssets.QuestMain, action, 1).Code);
    }

    [Fact]
    public void ActivationNotifiesTheClient()
    {
        var player = new Player(1, Assets);
        player.Tasks.StartTask(TaskAssets.QuestMain, 99962);
        Assert.Equal(0, player.ActivateQuest(TaskAssets.QuestMain, 99962).Result);
        var notification = Assert.Single(player.DrainGameplayChanges().OfType<SCTaskProgressUpdateNtf>());
        Assert.Equal(EnmTaskActionUpdateType.EtaskActionUpdateTypeActivate, notification.UpdateType);
        Assert.True(notification.UpdatedData.IsActivated);
    }

    [Fact]
    public void LocalVariableHasItsNativeDefault()
    {
        var player = new Player(1, Assets);
        var task = player.Tasks.StartTask(TaskAssets.QuestMain, 11002)!;
        var variable = Assert.Single(task.LocalVariables);
        Assert.Equal((10010u, 10086L), (variable.VarId, variable.Value));
    }

    [Fact]
    public void SessionVariableDoesNotReplaceSavedValue()
    {
        var player = new Player(1, Assets);
        player.Tasks.StartTask(TaskAssets.QuestMain, 11002);
        Assert.Equal(0, player.Tasks.UpdateVariable(1, 11002, 10010, long.MinValue, true));
        Assert.Equal(0, player.Tasks.UpdateVariable(1, 11002, 10010, long.MaxValue, false));
        Assert.Equal(long.MaxValue, player.Tasks.TaskDataOf(1, 11002)!.LocalVariables.Single().Value);
        var saved = player.Tasks.PersistentVariables;
        Assert.Equal(long.MinValue, saved.Single().Value);
        player.Tasks.LoadVariables(saved);
        Assert.Equal(long.MinValue, player.Tasks.TaskDataOf(1, 11002)!.LocalVariables.Single().Value);
    }

    [Fact]
    public void VariableOwnershipIsChecked()
    {
        var player = new Player(1, Assets);
        player.Tasks.StartTask(1, 11002);
        Assert.NotEqual(0, player.Tasks.UpdateVariable(1, 11001, 10010, 7, true));
        Assert.Empty(player.Tasks.PersistentVariables);
    }

    [Fact]
    public void Version32AdoptsNativeActivation()
    {
        var player = AtAction(1100100100);
        var document = JsonNode.Parse(JsonSerializer.Serialize(RoleSaveMapper.Capture(player)))!;
        document["schema_version"] = 32;
        foreach (var task in document["quests"]!["processing"]!.AsArray()) task!.AsObject().Remove("is_activated");
        var migrated = RoleSaveMigrations.Read(document.ToJsonString());
        var restored = new Player(2, Assets);
        RoleSaveMapper.Apply(restored, migrated);
        Assert.Equal(RoleSaveMigrations.CurrentVersion, migrated.SchemaVersion);
        Assert.True(restored.Tasks.TaskDataOf(1, 11001)!.IsActivated);
    }

    [Fact]
    public void CollectionSelectorIsNotAnItemCount()
    {
        var player = AtAction(3112201600);
        Assert.Equal(1u, player.Tasks.Maximum(1, 3112201600));
        player.Bag.Add(21700063, 1);
        Assert.DoesNotContain(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(action => action.ActionId == 3112201600));
        player.Collections.LoadGathered([40057]);
        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(action => action.ActionId == 3112201600));
    }

    [Fact]
    public void InstanceSelectorRequiresItsOwnCollection()
    {
        const ulong action = 610399000100;
        var player = AtAction(action, TaskAssets.POIQuest);
        player.Collections.LoadCollectedInstances([111662]);
        Assert.DoesNotContain(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == action));
        player.Collections.LoadCollectedInstances([111661, 111662]);
        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == action));
    }

    [Fact]
    public void BatchClueCommandGrantsEveryClue()
    {
        var player = AtAction(1101006600);
        Assert.Equal(0, player.ReportTaskAction(1, 1101006600, 1).Code);
        Assert.All(new ulong[] { 1004203, 1004201, 1004204 }, id => Assert.Contains(id, player.Cases.States[1004].Clues.Keys));
    }

    [Fact]
    public void ClueThresholdAcceptsTwoOfFive()
    {
        var player = AtAction(8070101805);
        player.Cases.OpenCase(2008, player.UtcNow);
        player.Cases.GiveClue(2008201, player.UtcNow);
        player.Cases.GiveClue(2008202, player.UtcNow);
        Assert.Equal(2u, player.Tasks.Maximum(1, 8070101805));
        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions
            .Any(action => action.ActionId == 8070101805 && action.Progress == 2 && action.MaxProgress == 2));
        Assert.Equal(80701018ul, player.Tasks.TaskDataOf(1, 80701)!.CurrentStep.StepId);
    }

    [Fact]
    public void RaceTargetRequiresTheNamedTrack()
    {
        var player = AtAction(2112003000);
        player.RecordTaskEvent(ServerTarget.CompleteHorseRace, 1);
        Assert.DoesNotContain(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == 2112003000));
        player.RecordTaskEvent(ServerTarget.CompleteHorseRace, 2);
        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == 2112003000));
    }

    [Fact]
    public void RaceQuestWaitsForACompletedRetry()
    {
        const ulong raceAction = 2112003000;
        const ulong track = 2;
        const uint rider = 1502;
        const uint unfinishedTime = 0;
        const uint finishTimeMs = 1000;
        var clock = new RaceClock();
        var player = AtAction(raceAction, clock: clock);

        Assert.Equal(0, player.UnlockHorseTrack(track).Result);
        Assert.Equal(0, player.JoinHorseTrack(track, rider).Result);
        Assert.Equal(0, player.StartHorseRace(track, rider).Result);
        Assert.Equal(0, player.SubmitHorseRace(track, unfinishedTime).Result);
        Assert.DoesNotContain(player.SettleServerTargets().SelectMany(outcome => outcome.Progress.SettledActions),
            row => row.ActionId == raceAction);

        Assert.Equal(0, player.StartHorseRace(track, rider).Result);
        clock.Now += TimeSpan.FromMilliseconds(finishTimeMs);
        Assert.Equal(0, player.SubmitHorseRace(track, finishTimeMs).Result);
        Assert.Equal(0, player.SubmitHorseRace(track, finishTimeMs).Result);
        var actions = player.SettleServerTargets().SelectMany(outcome => outcome.Progress.SettledActions);
        Assert.Equal(1u, Assert.Single(actions, row => row.ActionId == raceAction).Progress);
    }

    [Fact]
    public void LockTargetWaitsForTheNamedLock()
    {
        var player = AtAction(8030500200);
        player.LockPicking.Successful(20003);
        Assert.DoesNotContain(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == 8030500200));
        player.LockPicking.Successful(20002);
        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.SettledActions.Any(row => row.ActionId == 8030500200));
    }

    [Fact]
    public void NativeAutoClueStageAdvancesOnPlacement()
    {
        var player = new Player(1, Assets);
        player.Cases.Load([new CaseState {
            CaseId = 1006, Path = [1006101, 1006102, 1006103, 10061030],
            CompletedStages = [1006101, 1006102, 1006103, 10061030]
        }]);
        Assert.True(player.Cases.GiveClue(1006204, player.UtcNow));
        Assert.True(player.Cases.IsStageFinished(1006104));
        Assert.False(player.Cases.IsStageFinished(1006105));
    }

    [Fact]
    public void SpawnTargetPreservesItsRotation()
    {
        var player = AtAction(9100100900);
        player.Map.Load(212001001001, Assets.Starter.Savepoint, [], [], (0, 0, 0));
        player.SettleServerTargets();
        Assert.Equal(100001001001ul, player.Map.PreparedSpawn!.MapId);
        Assert.Equal(212001001001ul, player.Map.MapId);
        Assert.Equal(0, player.Map.BeginEnter(100001001001, 0).Code);
        Assert.Equal((150193, 50491, 32118), player.Map.Position);
        Assert.Equal(-118, player.Map.SpawnRotation().Y);
        Assert.Null(player.Map.PreparedSpawn);
    }

    [Fact]
    public void SettingsRestoreTheOriginalPreference()
    {
        var player = AtAction(112337010201, TaskAssets.POIQuest);
        var original = SettingValue(player, 160002);
        player.SettleServerTargets();
        Assert.Equal("2", SettingValue(player, 160002));
        player.Tasks.Load([(TaskAssets.POIQuest, 11233701u, 1123370104ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.SettleServerTargets();
        Assert.Equal(original, SettingValue(player, 160002));
        Assert.Empty(player.Settings.State.QuestOverrides);
    }

    [Fact]
    public void HidingACaseKeepsItsHistory()
    {
        var player = AtAction(1101000400);
        player.Cases.OpenCase(1001, player.UtcNow);
        Assert.Equal(0, player.ReportTaskAction(1, 1101000400, 1).Code);
        Assert.True(player.Cases.States[1001].Hidden);
        Assert.DoesNotContain(player.Cases.ToCaseData().ProcessingCase, row => row.CaseId == 1001);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScriptResetHonorsItsActivationFlag(bool active)
    {
        var action = Assets.Tasks.ServerTargetActions((int)ServerTarget.ResetTask)
            .First(row => row.ServerParam3 == (active ? "1" : "0") && (!active || Resettable(row)));
        var player = AtAction(action.Id, action.TaskType);
        Assert.True(TargetParameter.TryCount(action.ServerParam1, out var destination));
        Assert.True(TargetParameter.TryCount(action.ServerParam2, out var type));
        player.SettleServerTargets();
        Assert.Equal(active, player.Tasks.TaskDataOf(type, destination)!.IsActivated);
        Assert.True(player.Tasks.HasAppliedEffect(action.TaskType, action.Id));
    }

    private bool Resettable(Lunaria.Game.Resources.Tables.PTaskActionsTyped row) =>
        Assets.Tasks.Definition(uint.Parse(row.ServerParam2), uint.Parse(row.ServerParam1))!.Resettable == 1;

    private static string SettingValue(Player player, uint key) => player.Settings.Query().Modules
        .SelectMany(module => module.Settings).Single(setting => setting.Key == key).Value.ToStringUtf8();

    [Fact]
    public void ClientSettingsEchoDoesNotOverwriteTheOriginalPreference()
    {
        var player = AtAction(112337010201, TaskAssets.POIQuest);
        var original = SettingValue(player, 160002);
        player.SettleServerTargets();
        var current = player.Settings.Query();
        var request = new CSReqSetSetting { Version = current.Version };
        request.Changes.AddRange(current.Modules);
        Assert.Equal(0, player.Settings.Set(request));
        Assert.True(player.Settings.ReleaseQuest(TaskAssets.POIQuest, 11233701));
        Assert.Equal(original, SettingValue(player, 160002));
    }

    [Fact]
    public void NamespaceResetClearsItsVariables()
    {
        var player = new Player(1, Assets);
        player.Tasks.StartTask(1, 11002);
        player.Tasks.UpdateVariable(1, 11002, 10010, 77, true);
        player.Tasks.ResetNamespace(1);
        Assert.Empty(player.Tasks.PersistentVariables);
        Assert.Equal(10086L, player.Tasks.StartTask(1, 11002)!.LocalVariables.Single().Value);
    }

    [Fact]
    public void ResettingAnotherQuestKeepsThePreparedReturn()
    {
        var player = AtAction(9100100900);
        player.SettleServerTargets();
        player.Map.ClearQuestSpawn(1, 11002);
        Assert.NotNull(player.Map.PreparedSpawn);
        player.Map.ClearQuestSpawn(1, 91001);
        Assert.Null(player.Map.PreparedSpawn);
    }

    [Fact]
    public void EveryNativeServerTargetHasAnExplicitMeaning()
    {
        var unknown = Enumerable.Range(1, 100).Where(id => !Enum.IsDefined((ServerTarget)id))
            .SelectMany(id => Assets.Tasks.ServerTargetActions(id)).ToArray();
        Assert.Empty(unknown);
    }

    [Fact]
    public void ReadingALetterDoesNotRequireAReply()
    {
        var action = Assets.Tasks.ServerTargetActions((int)ServerTarget.ReadLetter).First();
        var player = AtAction(action.Id, action.TaskType);
        Assert.True(TargetParameter.TryCount(action.ServerParam1, out var letter));
        player.Affinities.PutLetter(new AffinityLetterState(letter, 1) { DeliveredAt = 2 });
        Assert.DoesNotContain(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        player.Affinities.PutLetter(new AffinityLetterState(letter, 1) { DeliveredAt = 2, ReadAt = 3 });
        Assert.Contains(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        Assert.Equal(0, player.Affinities.Letter(letter)!.ReplyAt);
    }

    [Fact]
    public void AcceptanceTargetWaitsForTheOfferedTask()
    {
        var action = Assets.Tasks.ServerTargetActions((int)ServerTarget.TaskAccepted).First();
        var player = AtAction(action.Id, action.TaskType);
        Assert.True(TargetParameter.TryCount(action.ServerParam1, out var offered));
        Assert.True(TargetParameter.TryCount(action.ServerParam2, out var type));
        Assert.DoesNotContain(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        Assert.NotNull(player.Tasks.StartTask(type, offered));
        Assert.Contains(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThoughtExperimentObjectiveNeedsAPassedAbyssLayer(bool passedBefore)
    {
        var action = Assets.Tasks.ServerTargetActions((int)ServerTarget.CompleteAbyss).Single();
        var passed = new AbyssSave { Layers = [new(1000, 1, 3, 1, [new(1, Assets.Abyss.Room(1000, 1, 1)!.Id, 30_000)])] };
        var player = AtAction(action.Id, action.TaskType);

        if (!passedBefore)
            Assert.DoesNotContain(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        player.Abyss.Load(passed);
        Assert.Contains(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
    }

    [Theory]
    [InlineData(100001001001ul, true)]
    [InlineData(100001004001ul, true)]
    [InlineData(203001001001ul, false)]
    public void ReturningToAnyRegionOfTheOpenWorldArrivesThere(ulong map, bool arrives)
    {
        const ulong returnAction = 4100800300;
        var player = AtAction(returnAction);
        player.Map.Load(map, Assets.Starter.Savepoint, [], [], (0, 0, 0));
        Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());

        Assert.Equal(arrives, player.SettleServerTargets().Any(result => result.Progress.SettledActions.Any(row => row.ActionId == returnAction)));
    }

    [Theory]
    [InlineData(267001001001ul, false)]
    [InlineData(100001001001ul, true)]
    public void TheStudyAfterTheResearchSocietyOnlyFailsBackInTheOpenWorld(ulong map, bool fails)
    {
        const uint quest = 70112;
        const ulong scene = 70112010, study = 70112009, arrival = 7011200900;
        var player = AtAction(arrival);
        player.Map.Load(map, Assets.Starter.Savepoint, [], [], (0, 0, 0));
        Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());

        Assert.Equal(fails, player.SettleMapArrival(map, arrived: true).Any(result => result.Progress.TaskFailed));
        Assert.Equal(fails ? scene : study, player.Tasks.ToPlayerTaskData().ProcessingTasks.Single(task => task.TaskId == quest).CurrentStep.StepId);
        if (fails) return;

        Assert.Equal(0, player.ReportTaskAction(TaskAssets.QuestMain, arrival, 1).Code);
        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, quest));
    }

    /// <summary>The client reports the trip into a nightmare as done seconds before it starts loading the map.</summary>
    [Theory]
    [InlineData(25200101u, 277001001001ul)]
    [InlineData(25200201u, 278001001001ul)]
    [InlineData(25200301u, 279001001001ul)]
    [InlineData(25200401u, 280001001001ul)]
    [InlineData(25200501u, 281001001001ul)]
    [InlineData(25200601u, 282001001001ul)]
    public async Task ANightmareOnlyFailsOnReturningToTheOpenWorld(uint quest, ulong nightmare)
    {
        const ulong openWorld = 100001004001;
        ulong entrance = quest * 100ul + 4, inside = quest * 100ul + 7, travel = (quest * 100ul + 6) * 100 + 2, guard = inside * 100 + 2;
        var player = AtAction(travel, TaskAssets.POIQuest);
        ulong Step() => player.Tasks.ToPlayerTaskData().ProcessingTasks.Single(task => task.TaskId == quest).CurrentStep.StepId;
        void Enter(ulong map)
        {
            Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
            Assert.Equal(0, player.Map.FinishEnter());
            player.SettleMapArrival(map, arrived: true);
        }

        player.Map.Load(openWorld, Assets.Starter.Savepoint, [], [], (0, 0, 0));
        Enter(openWorld);
        Assert.Equal(0, player.ReportTaskAction(TaskAssets.POIQuest, travel, 1).Code);
        player.SettleMapArrival(openWorld, settleMarkers: false);
        player.SettleServerTargets();
        Assert.Equal(inside, Step());

        // Until the map loads, neither asking for the tasks again nor reporting the guard is an arrival.
        using var metrics = new GameServerMetrics(new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
            new SessionClock(NullLogger<SessionClock>.Instance));
        var context = new NetContext(player, null!, new SessionCodec(new AesSession(new byte[16])), Channel.CreateUnbounded<byte[]>().Writer,
            Assets, metrics);
        player.TasksBootstrapped = true;
        await context.RunCommittedAsync(() => new HandleTaskList().OnPacket(context, new CSTaskList()), _ => Task.CompletedTask);
        Assert.Equal(inside, Step());
        player.ReportTaskAction(TaskAssets.POIQuest, guard, 1);
        Assert.Equal(inside, Step());

        Enter(nightmare);
        Assert.Equal(inside, Step());

        Enter(openWorld);
        Assert.Equal(entrance, Step());
    }

    /// <summary>A guard that names the map its own step plays on would fail the step on arrival.</summary>
    [Theory]
    [InlineData("QuestMain", TaskAssets.QuestMain)]
    [InlineData("POIQuest", TaskAssets.POIQuest)]
    public void MapGuardsHoldWhileTheRoleIsWhereTheStepPlays(string name, uint type)
    {
        var maps = Rows("P_MapDataTable").Select(row => row.GetProperty("id").GetUInt64()).Where(Assets.Maps.IsPlayable).ToArray();
        var failures = new List<string>();
        var tested = 0;

        foreach (var row in Rows("P_TaskSteps_" + name))
        {
            var step = row.GetProperty("id").GetUInt64();
            var guards = Assets.Tasks.FailureActions(type, step).Select(id => Assets.Tasks.Action(type, id)!)
                .Where(action => action.ServerTargetType == (int)ServerTarget.MapState).ToArray();
            if (guards.Length == 0 || Assets.Tasks.TaskOfStep(type, step) == 0) continue;

            foreach (var action in Assets.Tasks.Actions(type, step).Select(id => Assets.Tasks.Action(type, id)!))
            {
                var map = maps.FirstOrDefault(id => TaskManager.MatchesMap((ulong)action.MapId, id));
                // Waiting for a subquest names the world the player returns to once it is done.
                if (map == 0 || guards.Any(guard => TaskManager.MatchesMap(guard.ServerParam1, map))) continue;

                var player = AtAction(action.Id, type);
                player.Map.Load(map, Assets.Starter.Savepoint, [], [], (0, 0, 0));
                Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
                Assert.Equal(0, player.Map.FinishEnter());
                if (player.SettleServerTargets().Any(result => result.Progress.TaskFailed)) failures.Add($"{step} on {map}");
                tested++;
            }
        }

        Assert.True(tested > 0);
        Assert.True(failures.Count == 0, $"{failures.Count}/{tested}: {string.Join(", ", failures)}");
    }

    private JsonElement[] Rows(string table)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture.AssetsPath, "tables", table + ".json")));
        var root = document.RootElement.Clone();
        if (root.ValueKind == JsonValueKind.Object && root.EnumerateObject().Count() == 1) root = root.EnumerateObject().First().Value;
        return root.ValueKind == JsonValueKind.Array ? [.. root.EnumerateArray()] : [.. root.EnumerateObject().Select(row => row.Value)];
    }

    [Theory]
    [InlineData(ServerTarget.ShopPurchase)]
    public void SuccessfulGameplayEventsSatisfyTheirNativeObjectives(ServerTarget target)
    {
        var action = Assets.Tasks.ServerTargetActions((int)target).First();
        var player = AtAction(action.Id, action.TaskType);
        Assert.True(TargetParameter.TryId(action.ServerParam1, out var expected));
        Assert.DoesNotContain(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        if (expected != 0)
        {
            player.RecordTaskEvent(target, expected + 1);
            Assert.DoesNotContain(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
        }
        player.RecordTaskEvent(target, expected == 0 ? 1ul : expected);
        Assert.Contains(player.SettleServerTargets(), result => result.Progress.SettledActions.Any(row => row.ActionId == action.Id));
    }

    private sealed class RaceClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
