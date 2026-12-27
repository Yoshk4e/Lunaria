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

[Collection("quest-gameplay")]
public sealed class HouseGradeReplyTests(QuestGameplayFixture fixture) : IDisposable
{
    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    [Fact]
    public async Task LevelUpReplyPrecedesTheSystemChange()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.AcceptHouseNotifications();
        player.Houses.AddExperience(fixture.Data.Houses.Grade(1)!.HouseExp);
        player.DrainGameplayChanges();
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);

        await context.RunCommittedAsync(
            () => new HandleHouseSystem().Upgrade(context, new CSUpgradeHouseSysReq()), _ => Task.CompletedTask);

        var sent = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            sent.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        Assert.Equal([(uint)EClientServerCmds.ScUpgradeHouseSysRsp, (uint)EClientServerCmds.ScHouseSysChangeNtf],
            sent.Select(packet => packet.Head.Cmd));
        var reply = SCUpgradeHouseSysRsp.Parser.ParseFrom(sent[0].Body);
        Assert.Equal((0, 2u), (reply.Result, reply.HouseSysInfo.Level));
    }
}
