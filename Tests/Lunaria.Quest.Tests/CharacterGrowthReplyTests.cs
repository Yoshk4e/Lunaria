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
public sealed class CharacterGrowthReplyTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint PurpleBook = 11201003;

    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    private Player Fresh()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Wallet.Credit(player.Wallet.CoinMoneyType, 10_000_000);
        player.Bag.Add(PurpleBook, 100);
        player.DrainGameplayChanges();
        return player;
    }

    private async Task<List<CSMsgPkg>> Run(Player player, Func<NetContext, Task> handle)
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);
        await context.RunCommittedAsync(() => handle(context), _ => Task.CompletedTask);

        var sent = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            sent.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        return sent;
    }

    private static void AssertUpdateFollows(List<CSMsgPkg> sent, EClientServerCmds reply)
    {
        var replyAt = Assert.Single(Enumerable.Range(0, sent.Count), i => sent[i].Head.Cmd == (uint)reply);
        var updates = Enumerable.Range(0, sent.Count)
            .Where(i => sent[i].Head.Cmd == (uint)EClientServerCmds.ScNtfCharacterUpdate).ToList();
        Assert.NotEmpty(updates);
        Assert.All(updates, at => Assert.True(at > replyAt));
        // Costs come first: the client redraws its item counts when the reply arrives.
        Assert.True(replyAt > 0);
    }

    [Fact]
    public async Task LevelUpReplyPrecedesTheCharacterUpdate()
    {
        var player = Fresh();
        var id = player.Characters.All[0].InstId;
        var request = new CSCharacterLevelUp { InstId = id, Items = { new ItemIdCount { ItemId = PurpleBook, Count = 1 } } };

        var sent = await Run(player, context => new HandleCharacterLevelUp().OnPacket(context, request));

        AssertUpdateFollows(sent, EClientServerCmds.ScResCharacterLevelUp);
        var body = sent.Single(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScResCharacterLevelUp).Body;
        Assert.Equal(6u, SCCharacterLevelUp.Parser.ParseFrom(body).CurrentData.Level);
    }

    [Fact]
    public async Task BreakReplyPrecedesTheCharacterUpdate()
    {
        var player = Fresh();
        var id = player.Characters.All[0].InstId;
        Assert.Equal(0, player.LevelUpCharacter(id, [new ItemGrant(PurpleBook, 100)]).Code);
        foreach (var cost in player.Characters.NextBreak(id)!.CostItems)
            player.Bag.Add(cost.ItemId, cost.Count);
        player.DrainGameplayChanges();

        var sent = await Run(player, context =>
            new HandleCharacterLevelBreak().OnPacket(context, new CSCharacterLevelBreak { InstId = id }));

        AssertUpdateFollows(sent, EClientServerCmds.ScCharacterLevelBreak);
        var body = sent.Single(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScCharacterLevelBreak).Body;
        Assert.Equal(1u, SCCharacterLevelBreak.Parser.ParseFrom(body).CurrentData.BreakLevel);
    }
}
