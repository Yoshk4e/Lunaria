using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class TaskStepProgressTests(QuestGameplayFixture fixture)
{
    private const uint Prologue = 10001;

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    public void CurrentStepIsReachedButNotPassed(int targetIndex, bool reached, bool passed)
    {
        var player = new Player(1, fixture.Data);
        var steps = fixture.Data.Tasks.Steps(TaskAssets.QuestMain, Prologue);
        player.Tasks.Load([(TaskAssets.QuestMain, Prologue, steps[1], Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        Assert.Equal(reached, player.Tasks.HasReachedStep(TaskAssets.QuestMain, Prologue, steps[targetIndex]));
        Assert.Equal(passed, player.Tasks.HasPassedStep(TaskAssets.QuestMain, Prologue, steps[targetIndex]));
        Assert.Equal(passed, player.Tasks.HasPassedStep(TaskAssets.QuestMain, steps[targetIndex]));
        Assert.False(player.Tasks.HasReachedStep(TaskAssets.QuestMain, Prologue, ulong.MaxValue));
        Assert.False(player.Tasks.CanReachStep(TaskAssets.QuestMain, Prologue, ulong.MaxValue));
    }

    [Fact]
    public void FinishedQuestsPassOnlyTheirOwnSteps()
    {
        var player = new Player(1, fixture.Data);
        var step = fixture.Data.Tasks.FirstStep(TaskAssets.QuestMain, Prologue);
        player.Tasks.Load([], [(TaskAssets.QuestMain, Prologue)]);

        Assert.True(player.Tasks.HasReachedStep(TaskAssets.QuestMain, Prologue, step));
        Assert.True(player.Tasks.HasPassedStep(TaskAssets.QuestMain, step));
        Assert.False(player.Tasks.HasPassedStep(TaskAssets.QuestMain, 11002, step));
        Assert.False(player.Tasks.HasPassedStep(TaskAssets.POIQuest, Prologue, step));
        Assert.False(player.Tasks.HasPassedStep(TaskAssets.QuestMain, Prologue, ulong.MaxValue));
    }

    [Fact]
    public void UnstartedQuestsHaveNoReachedSteps()
    {
        var player = new Player(1, fixture.Data);
        var step = fixture.Data.Tasks.FirstStep(TaskAssets.QuestMain, Prologue);

        Assert.False(player.Tasks.HasReachedStep(TaskAssets.QuestMain, Prologue, step));
        Assert.False(player.Tasks.HasPassedStep(TaskAssets.QuestMain, step));
    }
}
