using System.Text.Json;
using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class HordeSettlementRetryTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint Dungeon = 11120201;
    private const uint RunKills = 40;
    private const uint RewardBook = 11201003;
    private const EBattleType BattleType = EBattleType.EnmBattleTypeHorde;

    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    [Fact]
    public async Task CommittedResultSurvivesReconnect()
    {
        var player = AfterHordeBattle();
        var request = FinishRequest();
        var original = await Submit(player, request);
        Assert.Equal(0, original.Reply.Result);
        Assert.Equal(RunKills, original.Reply.HordeData.KillCount);
        Assert.NotEmpty(original.Reply.RewardList);

        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(original.Save));
        Assert.Null(restored.Dungeons.Current);
        var retry = await Submit(restored, request.Clone());

        Assert.Equal(original.Reply, retry.Reply);
        Assert.Single(retry.Commands);
        Assert.Equal(player.Wallet.Coin, restored.Wallet.Coin);
        Assert.Equal(player.Bag.CountOf(RewardBook), restored.Bag.CountOf(RewardBook));
        Assert.Equal(1u, restored.Dungeons.Finishes[Dungeon]);
    }

    [Fact]
    public async Task DifferentResultsCannotReplayTheReceipt()
    {
        var player = AfterHordeBattle();
        var request = FinishRequest();
        Assert.Equal(0, (await Submit(player, request)).Reply.Result);

        var different = request.Clone();
        different.HordeData.KillCount++;
        Assert.Equal((int)EnmTextCode.EnmTextDungeonsNotIn, (await Submit(player, different)).Reply.Result);
        Assert.Equal(0, (await Submit(player, request)).Reply.Result);
    }

    [Fact]
    public async Task EnteringANewDungeonExpiresTheReceipt()
    {
        var player = AfterHordeBattle();
        var request = FinishRequest();
        Assert.Equal(0, (await Submit(player, request)).Reply.Result);

        player.Dungeons.Enter(Dungeon, 0, 1);
        Assert.Equal(0, player.FinishDungeon(Dungeon, victory: false, leave: true, hordeKills: 0, replay: false).Code);

        Assert.Equal((int)EnmTextCode.EnmTextDungeonsNotIn, (await Submit(player, request)).Reply.Result);
    }

    private static CSDungeonsFinish FinishRequest() => new() {
        DungeonsId = Dungeon, Victory = true, HordeData = new HordeFinishDataReq { KillCount = RunKills }
    };

    private Player AfterHordeBattle()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Dungeons.Enter(Dungeon, 0, 1);
        var run = player.Dungeons.Current!;
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = BattleType, BattleFieldId = run.BattleId, BattlePlayId = run.PlayId
        }));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleType = BattleType, BattleUid = uid, BattleFieldId = run.BattleId }));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleType = BattleType, BattleUid = uid, BattleFieldId = run.BattleId, BattlePlayId = run.PlayId,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        }).Result);
        player.DrainGameplayChanges();
        return player;
    }

    private async Task<CommittedSettlement> Submit(Player player, CSDungeonsFinish request)
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var ctx = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);
        var save = "";
        await ctx.RunCommittedAsync(() => new HandleDungeonsFinish().OnPacket(ctx, request), committed => {
            save = JsonSerializer.Serialize(RoleSaveMapper.Capture(committed), SaveJson.Options);
            return Task.CompletedTask;
        });

        var packets = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var frame))
        {
            using var reader = new FrameReader(new MemoryStream(frame));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            packets.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        var reply = Assert.Single(packets, packet => packet.Head.Cmd == (uint)EClientServerCmds.ScDungeonsFinish);
        return new(SCDungeonsFinish.Parser.ParseFrom(reply.Body), save, packets.Select(packet => packet.Head.Cmd).ToArray());
    }

    private sealed record CommittedSettlement(SCDungeonsFinish Reply, string Save, IReadOnlyList<uint> Commands);
}
