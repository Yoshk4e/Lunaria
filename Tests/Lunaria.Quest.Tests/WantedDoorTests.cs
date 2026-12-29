using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedDoorTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint Entry = 10101;
    private const uint StepBeforeShop = 3;
    private const uint ShopRoom = 15;
    private const string QuestUnlockingWanted = "41002";

    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    private Player BeforeTheShop()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, StepBeforeShop).Single();
        player.Wanted.Load([], run with {
            Step = StepBeforeShop,
            NextEvents = [ShopRoom],
            Current = run.Current with {
                ProcessId = process.Id, EventId = fixture.Data.WantedEventPools.Entries(process.Pool[0])[0].EventId,
                EventDone = true, Awards = []
            }
        });
        player.DrainGameplayChanges();
        return player;
    }

    private async Task<List<CSMsgPkg>> Interact(Player player, uint npcId)
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);
        await context.RunCommittedAsync(
            () => new HandleWantedNpcInteract().OnPacket(context, new CSWantedNpcInteractReq { NpcId = npcId }), _ => Task.CompletedTask);

        var sent = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            sent.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        return sent;
    }

    /// <summary>
    /// A shop room is finished on entry, so its doors arrive with it. The client places them in the room of the step it
    /// knows: announced before the step, they end up in the room the player just left.
    /// </summary>
    [Fact]
    public async Task TheNewStepPrecedesTheDoorsOfAShopRoom()
    {
        var player = BeforeTheShop();
        var door = fixture.Data.Wanted.Event(ShopRoom)!.DoorNpcId;

        var sent = await Interact(player, door);

        var stepAt = sent.FindIndex(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScWantedStepNtf);
        var npcsAt = sent.FindIndex(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScWantedNpcNtf);
        Assert.True(stepAt >= 0);
        Assert.True(npcsAt > stepAt);
        Assert.Equal(ShopRoom, SCWantedStepNtf.Parser.ParseFrom(sent[stepAt].Body).StepData.EventId);

        var npcs = SCWantedNpcNtf.Parser.ParseFrom(sent[npcsAt].Body);
        Assert.Contains(door, npcs.RemoveIds);
        Assert.Contains(npcs.AddIds, npc => npc.EventTo != 0);
    }
}
