using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Tracking a task with trackToLoad makes the client ask for its loadTaskList (C_TaskTaskUITable), started or not.</summary>
[Collection("quest-gameplay")]
public sealed class TaskGetReplyTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint QuestMain = 1;
    private const uint Loaded = 70119;

    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    private async Task<TaskOneData> Get(Player player, uint task)
    {
        var context = new NetContext(player, null!, new SessionCodec(new AesSession(new byte[16])),
            Channel.CreateUnbounded<byte[]>().Writer, fixture.Data, _metrics);
        var reply = await new HandleTaskGet().OnPacket(context,
            new CSTaskGetReq { Task = { new TaskIdType { TaskType = QuestMain, TaskId = task } } });
        return Assert.Single(reply.Tasks);
    }

    [Fact]
    public async Task TaskThatHasNotStartedIsDescribedWithoutStartingIt()
    {
        var player = new Player(1, fixture.Data);

        var row = await Get(player, Loaded);

        Assert.Equal(0, row.Result);
        Assert.False(row.Finished);
        Assert.NotNull(row.Task);
        Assert.Equal((Loaded, QuestMain, false), (row.Task.TaskId, row.Task.TaskType, row.Task.IsActivated));
        Assert.Equal(fixture.Data.Tasks.FirstStep(QuestMain, Loaded), row.Task.CurrentStep.StepId);
        Assert.False(player.Tasks.IsProcessing(QuestMain, Loaded));

        // The quest that owns it must still be able to start it.
        Assert.NotNull(player.Tasks.StartTask(QuestMain, Loaded));
        Assert.True((await Get(player, Loaded)).Task.IsActivated);
    }

    [Fact]
    public async Task UnknownTaskIsStillRefused()
    {
        var row = await Get(new Player(1, fixture.Data), 1);

        Assert.Equal((int)EnmTextCode.EnmTextTaskIdNotFound, row.Result);
        Assert.Null(row.Task);
    }
}
