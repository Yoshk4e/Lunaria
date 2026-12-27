using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoryReturnTests(QuestGameplayFixture fixture)
{
    private const ulong CafeMap = 100001001001;
    private const uint Cafe = 11002;
    private const uint MindPalace = 91001;
    private const ulong WaitForMindPalace = 11002009;
    private const ulong BeforeMindPalace = 11002006;

    private Player ArriveAtCafe(ulong palaceStep)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Tasks.Load([
            (TaskAssets.QuestMain, Cafe, WaitForMindPalace, Array.Empty<(ulong, uint, uint)>().AsEnumerable()),
            (TaskAssets.QuestMain, MindPalace, palaceStep, Array.Empty<(ulong, uint, uint)>().AsEnumerable())
        ], []);
        player.Map.Load(CafeMap, 0, [], [], (0, 0, 0));
        Assert.True(player.Map.BeginEnter(CafeMap, 0).Ok);
        Assert.Equal(0, player.Map.FinishEnter());
        return player;
    }

    [Fact]
    public void CompletedMindPalaceContinuesTheCafeScene()
    {
        var player = ArriveAtCafe(palaceStep: 91001010);

        var outcomes = player.SettleMapArrival(CafeMap);

        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, MindPalace));
        Assert.DoesNotContain(outcomes, outcome => outcome.Progress.TaskId == Cafe && outcome.Progress.TaskFailed);
        var steps = fixture.Data.Tasks.Steps(TaskAssets.QuestMain, Cafe).ToList();
        var current = player.Tasks.TaskDataOf(TaskAssets.QuestMain, Cafe)!.CurrentStep.StepId;
        Assert.True(steps.IndexOf(current) > steps.IndexOf(WaitForMindPalace), $"cafe quest is at step {current}");
    }

    [Fact]
    public void AbandonedMindPalaceStillRollsBack()
    {
        var player = ArriveAtCafe(palaceStep: 91001004);

        var outcomes = player.SettleMapArrival(CafeMap);

        Assert.False(player.Tasks.IsFinished(TaskAssets.QuestMain, MindPalace));
        Assert.Contains(outcomes, outcome => outcome.Progress.TaskId == Cafe && outcome.Progress.TaskFailed);
        Assert.Equal(BeforeMindPalace, player.Tasks.TaskDataOf(TaskAssets.QuestMain, Cafe)!.CurrentStep.StepId);
    }
}
