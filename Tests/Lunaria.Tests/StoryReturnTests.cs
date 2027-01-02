using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class StoryReturnTests(BundledGameplayFixture fixture)
{
    private const ulong CafeMap = 100001001001;
    private const ulong PalaceMap = 212001001001;
    private static readonly (int X, int Y, int Z) CafePosition = (153083, 40326, 32111);

    private Player AtCafe()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([
            (1u, 11002u, 11002009ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable()),
            (1u, 91001u, 91001001ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())
        ], []);
        Enter(player, CafeMap);
        Assert.True(player.Map.SyncPosition(CafePosition));
        return player;
    }

    private static void Enter(Player player, ulong map)
    {
        Assert.True(player.Map.BeginEnter(map, 0).Ok);
        Assert.Equal(0, player.Map.FinishEnter());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MindPalace_CompletedVisitResumesCafeSceneAndPosition(bool reconnect)
    {
        var player = AtCafe();
        Assert.True(player.Map.BeginEnter(PalaceMap, 0).Ok);
        Assert.False(player.ReportTaskAction(1, 9100100100, 1).Outcome!.Progress.Recorded);
        Assert.Equal(0, player.Map.FinishEnter());
        Assert.DoesNotContain(player.SettleMapArrival(PalaceMap), o => o.Progress.TaskFailed);
        Assert.Equal(91001002ul, player.Tasks.TaskDataOf(1, 91001)!.CurrentStep.StepId);
        Assert.True(player.Map.SyncPosition((567, -2093, 7)));

        foreach (var id in new ulong[] { 9100100200, 9100100300, 9100100400, 9100100500,
                     9100100600, 9100100601, 9100100602, 9100100700, 9100101100, 9100100800 })
        {
            Assert.Equal(0, player.ReportTaskAction(1, id, 1).Code);
            Assert.DoesNotContain(player.SettleServerTargets(), o => o.Progress.TaskFailed);
        }

        if (reconnect)
        {
            var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
            player = new Player(2, fixture.Data);
            RoleSaveMapper.Apply(player, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
            Enter(player, PalaceMap);
        }

        Assert.True(player.Map.BeginEnter(CafeMap, 0).Ok);
        Assert.Equal((150193, 50491, 32118), player.Map.Position);
        Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
        Assert.False(player.ReportTaskAction(1, 9100101001, 1).Outcome!.Progress.Recorded);
        Assert.Equal(0, player.Map.FinishEnter());
        var outcomes = player.SettleMapArrival(CafeMap);
        Assert.DoesNotContain(outcomes, o => o.Progress.TaskFailed);
        Assert.All(outcomes, o => Assert.False(o.Delivery.HasChanges));
        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, 91001));
        Assert.Equal(11002027ul, player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.StepId);
        Assert.Equal(11002027ul, player.Tasks.ToPlayerTaskData().ProcessingTasks
            .Single(t => t.TaskId == 11002).CurrentStep.StepId);
        Assert.Empty(player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.Actions);
        Assert.Equal(0, player.ReportTaskAction(1, 1100202700, 1).Code);
        Assert.Equal(11002010ul, player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.StepId);
        var scene = fixture.Data.Tasks.Action(1, 1100201000)!;
        Assert.Equal(11, scene.TargetType);
        Assert.Equal("30011", scene.ClientParam1);
        Assert.Empty(player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.Actions);
        Assert.Null(player.Map.ReturnPoint);
        Assert.Empty(player.SettleServerTargets());
        Assert.Empty(player.ReportTaskAction(1, 9100101001, 1).Outcome!.AllNotifications);
    }

    [Fact]
    public void MindPalace_AbandonedVisitStillRollsBackWithoutRewards()
    {
        var player = AtCafe();
        Enter(player, PalaceMap);
        player.SettleMapArrival(PalaceMap);
        Enter(player, CafeMap);
        var outcomes = player.SettleMapArrival(CafeMap);
        Assert.Contains(outcomes, o => o.Progress.TaskId == 11002 && o.Progress.TaskFailed);
        Assert.All(outcomes, o => Assert.False(o.Delivery.HasChanges));
        Assert.False(player.Tasks.IsFinished(1, 91001));
        Assert.Equal(11002006ul, player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.StepId);
        Assert.Equal(CafePosition, player.Map.Position);
    }

    [Fact]
    public void ReturnPoint_SurvivesStoryMapHops()
    {
        var player = AtCafe();
        Enter(player, PalaceMap);
        Enter(player, 207001001001);
        Assert.Equal(CafeMap, player.Map.ReturnPoint!.MapId);
        Enter(player, CafeMap);
        Assert.Equal(CafePosition, player.Map.Position);
        Assert.Null(player.Map.ReturnPoint);
    }

    [Theory]
    [InlineData(true, 11002027ul, true)]
    [InlineData(false, 11002027ul, false)]
    [InlineData(true, 11002008ul, false)]
    [InlineData(true, 11002010ul, false)]
    public void LegacySave_OnlyRecoversTheCompletedStrandedContinuation(bool finished, ulong step, bool recovered)
    {
        var player = new Player(1, fixture.Data);
        var snapshot = RoleSaveMapper.Capture(player) with {
            Map = new RoleSaveDocument.MapSave { MapId = PalaceMap, X = 567, Y = -2093, Z = 7 },
            Quests = new RoleSaveDocument.QuestsSave {
                Processing = [new() { TaskType = 1, Task = 11002, Step = step }],
                Finished = finished ? [new() { TaskType = 1, Task = 91001 }] : []
            }
        };
        RoleSaveMapper.Apply(player, snapshot);
        Assert.Equal(recovered ? CafeMap : PalaceMap, player.Map.MapId);
        Assert.Equal(step, player.Tasks.TaskDataOf(1, 11002)!.CurrentStep.StepId);
        Assert.Equal(finished, player.Tasks.IsFinished(1, 91001));
        Assert.Equal(MapPhase.Idle, player.Map.Phase);
        if (recovered)
        {
            Assert.Equal((150193, 50491, 32118), player.Map.Position);
            Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
            Assert.True(player.Map.IsDirty);
            var repaired = RoleSaveMapper.Capture(player);
            RoleSaveMapper.Apply(player, repaired);
            Assert.Equal(JsonSerializer.Serialize(repaired.Map), JsonSerializer.Serialize(RoleSaveMapper.Capture(player).Map));
        }
    }
}
