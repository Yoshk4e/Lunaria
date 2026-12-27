using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoryWorldTrackingTests(QuestGameplayFixture fixture)
{
    private const uint MindPalace = 91001;
    private static readonly TaskIdType Task = new() { TaskType = TaskAssets.QuestMain, TaskId = MindPalace };

    [Fact]
    public void QuestCanBeTrackedInAWorldWithoutAWorldRow()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.StartTask(TaskAssets.QuestMain, MindPalace);

        Assert.Equal(0, player.Tasks.TrackTask(212, Task));

        var saved = player.Tasks.TrackedTasks;
        player.Tasks.LoadTracking(saved);
        Assert.Contains(player.Tasks.TrackedTasks, row => row is { WorldId: 212, TaskId: MindPalace });
        Assert.Equal(0, player.Tasks.CancelTrackedTask(212, Task));
    }

    [Theory]
    [InlineData(103ul)]
    [InlineData(999999ul)]
    public void ChildAndUnknownWorldsAreStillRejected(ulong world)
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.StartTask(TaskAssets.QuestMain, MindPalace);

        Assert.Equal((int)EnmTextCode.EnmTextWrongParam, player.Tasks.TrackTask(world, Task));
    }
}
