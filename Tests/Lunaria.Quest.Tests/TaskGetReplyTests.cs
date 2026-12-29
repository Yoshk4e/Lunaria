using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Proto;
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
    private const uint Story = 70112;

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

    /// <summary>Lets quest 70112 start 70110 and 70111, and returns what the client is told about each task.</summary>
    private async Task<ILookup<uint, EnmTaskActionUpdateType>> StartFromTheStory(Player player)
    {
        var aes = new AesSession(new byte[16]);
        var outbound = Channel.CreateUnbounded<byte[]>();
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);
        foreach (var action in new[] { 7011201400UL, 7011201401UL })
            await context.NotifyAsync(player.ReportTaskAction(QuestMain, action, 1).Outcome!.AllNotifications);

        var updates = new List<SCTaskProgressUpdateNtf>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            var message = CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes));
            if (message.Head.Cmd == MessageCmdRegistry.CmdIdOf(new SCTaskProgressUpdateNtf()))
                updates.Add(SCTaskProgressUpdateNtf.Parser.ParseFrom(message.Body));
        }
        Assert.All(updates.Where(update => update.UpdatedData.TaskId != Story), update => Assert.True(update.UpdatedData.IsActivated));
        return updates.ToLookup(update => update.UpdatedData.TaskId, update => update.UpdateType);
    }

    private Player PlayerAtTheStepThatStartsThem()
    {
        var player = new Player(1, fixture.Data) { TasksBootstrapped = true };
        player.Tasks.Load([(QuestMain, Story, 70112014UL, [])], []);
        return player;
    }

    [Fact]
    public async Task LoadedTaskIsActivatedWhenTheStoryStartsIt()
    {
        const uint loaded = 70110, notLoaded = 70111;
        var player = PlayerAtTheStepThatStartsThem();
        Assert.False((await Get(player, loaded)).Task.IsActivated);

        var updates = await StartFromTheStory(player);

        Assert.Equal([EnmTaskActionUpdateType.EtaskActionUpdateTypeNew, EnmTaskActionUpdateType.EtaskActionUpdateTypeActivate], updates[loaded]);
        Assert.Equal([EnmTaskActionUpdateType.EtaskActionUpdateTypeNew], updates[notLoaded]);
    }

    [Fact]
    public async Task ActivationIsForgottenWhenTheClientLogsInAgain()
    {
        const uint loaded = 70110;
        var player = PlayerAtTheStepThatStartsThem();
        await Get(player, loaded);
        player.Tasks.ForgetLoadedTasks();

        Assert.Equal([EnmTaskActionUpdateType.EtaskActionUpdateTypeNew], (await StartFromTheStory(player))[loaded]);
    }

    [Fact]
    public async Task UnknownTaskIsStillRefused()
    {
        var row = await Get(new Player(1, fixture.Data), 1);

        Assert.Equal((int)EnmTextCode.EnmTextTaskIdNotFound, row.Result);
        Assert.Null(row.Task);
    }
}
