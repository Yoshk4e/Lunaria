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
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "entry-test", "entry-test", DateTimeOffset.UtcNow);
        player.Roles.Load([new RoleRow(1, 1, 0, "", "", 0, false, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.Tasks.EnsureStarted();
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        player.GrantRewards([new ItemGrant(1, 42)], EnmItemReason.EnmItemChangeNormal);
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
        var commands = new List<uint>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            commands.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)).Head.Cmd);
        }
        Assert.Equal((uint)EClientServerCmds.ScFinEnterMap, commands[0]);
        Assert.Contains((uint)EClientServerCmds.ScMoneyUpdate, commands.Skip(1));
    }
}
