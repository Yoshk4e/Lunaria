using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class TaskTrackingCancelTests(QuestGameplayFixture fixture)
{
    private const ulong World = 100;
    private const uint Tracked = 11020;
    private const uint Other = 11034;

    private static TaskIdType Task(uint id) => new() { TaskType = 1, TaskId = id };

    private Player TrackingATask()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.LoadTracking([new(World, 1, Tracked)]);
        return player;
    }

    [Fact]
    public void TrackedTaskIsCancelledAndARepeatIsAccepted()
    {
        var player = TrackingATask();

        Assert.Equal(0, player.Tasks.CancelTrackedTask(World, Task(Tracked)));
        Assert.Empty(player.Tasks.TrackedTasks);
        Assert.Equal(0, player.Tasks.CancelTrackedTask(World, Task(Tracked)));
    }

    [Fact]
    public void CancellingAnotherTaskKeepsTheTrackedOne()
    {
        var player = TrackingATask();

        Assert.Equal(0, player.Tasks.CancelTrackedTask(World, Task(Other)));
        Assert.Equal(Tracked, Assert.Single(player.Tasks.TrackedTasks).TaskId);
    }

    [Fact]
    public void UnknownTaskIsStillRefused() =>
        Assert.NotEqual(0, TrackingATask().Tasks.CancelTrackedTask(World, Task(1)));
}
