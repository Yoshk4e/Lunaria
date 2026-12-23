using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StarterMapTests(QuestGameplayFixture fixture)
{
    private const ulong OpeningMap = 900001001001;
    private const ulong AirshipMap = 205001001001;
    private const uint PrologueTask = 10001;

    [Fact]
    public void FreshRoleStartsOnOpeningQuestMap()
    {
        var player = new Player(1, fixture.Data);
        var first = fixture.Data.Tasks.FirstStep(TaskAssets.QuestMain, TaskAssets.OpeningTaskId);
        var action = fixture.Data.Tasks.Action(TaskAssets.QuestMain,
            fixture.Data.Tasks.Actions(TaskAssets.QuestMain, first).First())!;
        Assert.Equal(OpeningMap, player.Map.MapId);
        Assert.Equal(action.MapId, fixture.Data.Maps.Map(player.Map.MapId)!.WorldId);
        Assert.Equal(fixture.Data.Maps.SpawnPos(OpeningMap), player.Map.Position);
        Assert.Equal(OpeningMap, fixture.Data.Starter.FallbackMap);
    }

    [Fact]
    public void PrologueWaitsForAirshipEntry()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.EnsureStarted();
        Assert.Equal(1000107ul, player.Tasks.TaskDataOf(TaskAssets.QuestMain, PrologueTask)!.CurrentStep.StepId);
        player.SettleMapArrival(OpeningMap);
        Assert.Equal(1000107ul, player.Tasks.TaskDataOf(TaskAssets.QuestMain, PrologueTask)!.CurrentStep.StepId);
        Assert.Equal(0, player.Map.BeginEnter(AirshipMap, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        player.SettleMapArrival(AirshipMap);
        Assert.Equal(1000110ul, player.Tasks.TaskDataOf(TaskAssets.QuestMain, PrologueTask)!.CurrentStep.StepId);
        Assert.False(player.Tasks.IsFinished(TaskAssets.QuestMain, PrologueTask));
    }
}
