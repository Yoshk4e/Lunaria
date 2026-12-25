using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StarterQuestTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void FreshRoleUsesNativeInitialQuests()
    {
        var player = new Player(1, fixture.Data);

        player.Tasks.EnsureStarted();

        Assert.Equal(new uint[] { 10001, 99980 },
            player.Tasks.Processing.Keys.Where(key => key.Type == TaskAssets.QuestMain).Select(key => key.Id));
        Assert.Equal(new uint[] { 1001, 9006 },
            player.Tasks.Processing.Keys.Where(key => key.Type == TaskAssets.POIQuest).Select(key => key.Id));
        Assert.False(player.Tasks.IsProcessing(TaskAssets.QuestMain, 910001));
        Assert.False(player.Tasks.IsProcessing(TaskAssets.QuestMain, 910007));
    }

    [Fact]
    public void ExistingProgressDoesNotReceiveInitialQuests()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([], [(TaskAssets.QuestMain, TaskAssets.OpeningTaskId)]);

        Assert.Empty(player.Tasks.EnsureStarted());
        Assert.Empty(player.Tasks.Processing);
    }

    [Theory]
    [InlineData(19u, 31100u, false)]
    [InlineData(20u, 31100u, true)]
    [InlineData(29u, 31101u, false)]
    [InlineData(30u, 31101u, true)]
    public void BreakthroughQuestsRespectNativeLevelGates(uint level, uint task, bool expected)
    {
        var player = new Player(1, fixture.Data);
        player.Progress.Load(level, 0, 0, 240, player.UtcNow);

        player.TaskAcceptanceData();

        Assert.Equal(expected, player.Tasks.IsProcessing(TaskAssets.QuestMain, task));
    }

    [Fact]
    public void HiddenDependencyWaitsForItsQuest()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.EnsureStarted();
        player.TaskAcceptanceData();
        Assert.False(player.Tasks.IsProcessing(TaskAssets.QuestMain, 31093));
        player.Tasks.Load([], [(TaskAssets.QuestMain, 11006u)]);

        player.TaskAcceptanceData();

        Assert.True(player.Tasks.IsProcessing(TaskAssets.QuestMain, 31093));
        player.TaskAcceptanceData();
        Assert.Single(player.Tasks.Processing.Keys, key => key == (TaskAssets.QuestMain, 31093u));
    }

    [Fact]
    public void HiddenDependencyRequiresAllMandatoryQuests()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([], [(TaskAssets.QuestMain, 80702u)]);
        player.TaskAcceptanceData();
        Assert.False(player.Tasks.IsProcessing(TaskAssets.QuestMain, 80704));
        player.Tasks.Load([], [(TaskAssets.QuestMain, 80702u), (TaskAssets.QuestMain, 80703u)]);

        player.TaskAcceptanceData();

        Assert.True(player.Tasks.IsProcessing(TaskAssets.QuestMain, 80704));
    }
}
