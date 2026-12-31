using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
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
public sealed class WorldEntryNotificationTests(QuestGameplayFixture fixture)
{
    [Fact]
    public async Task SnapshotPrecedesArrivalChangesAfterCommit()
    {
        var player = NewPlayer();
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        player.GrantRewards([new ItemGrant(1, 42)], EnmItemReason.EnmItemChangeNormal);

        var commands = (await FinishEnter(player)).Select(packet => packet.Head.Cmd).ToList();

        Assert.Equal((uint)EClientServerCmds.ScFinEnterMap, commands[0]);
        Assert.Contains((uint)EClientServerCmds.ScMoneyUpdate, commands.Skip(1));
    }

    [Fact]
    public async Task DemoCharactersAreTakenBackOnReturnFromTheirDungeon()
    {
        const uint demo = 310003;
        const ulong city = 100001001001;
        var player = NewPlayer();
        Assert.Equal(0, player.Map.BeginEnter(city, 0).Code);
        await FinishEnter(player);

        Assert.Equal(0, player.EnterDungeon(demo, 0, 1).Code);
        Assert.Equal(0, player.Map.BeginEnter(fixture.Data.Dungeons.Dungeon(demo)!.MapId, 0).Code);
        Assert.DoesNotContain(await FinishEnter(player), IsRemoval);
        var trials = player.CurrentTeamMembers().ToArray();
        Assert.Equal(trials, player.TemporaryCharacters().Select(trial => trial.InstId));

        Assert.Equal(0, player.FinishDungeon(demo, victory: false, leave: true, hordeKills: 0, replay: false).Code);
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCTmpCharacterDelNtf);
        Assert.Equal(0, player.Map.BeginEnter(city, 0).Code);
        var packets = await FinishEnter(player);

        Assert.Equal((uint)EClientServerCmds.ScFinEnterMap, packets[0].Head.Cmd);
        Assert.Equal(trials, SCTmpCharacterDelNtf.Parser.ParseFrom(Assert.Single(packets, IsRemoval).Body).List);
        Assert.Empty(player.TemporaryCharacters());
    }

    private static bool IsRemoval(CSMsgPkg packet) => packet.Head.Cmd == (uint)EClientServerCmds.ScTmpCharacterDelNtf;

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "entry-test", "entry-test", DateTimeOffset.UtcNow);
        player.Roles.Load([new RoleRow(1, 1, 0, "", "", 0, false, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.Tasks.EnsureStarted();
        return player;
    }

    private async Task<List<CSMsgPkg>> FinishEnter(Player player)
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        using var metrics = new GameServerMetrics(
            new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
            new SessionClock(NullLogger<SessionClock>.Instance));
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, metrics);
        var handler = new HandleFinEnterMap(NullLogger<HandleFinEnterMap>.Instance);
        var committed = false;

        await context.RunCommittedAsync(() => handler.OnPacket(context, new CSFinEnterMap { RoleId = 1 }), savedPlayer => {
            Assert.False(outbound.Reader.TryPeek(out _));
            committed = true;
            return Task.CompletedTask;
        });

        Assert.True(committed);
        var packets = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            packets.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        return packets;
    }
}
