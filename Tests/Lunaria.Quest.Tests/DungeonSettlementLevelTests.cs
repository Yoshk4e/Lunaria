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
public sealed class DungeonSettlementLevelTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint WorldLevelTask = 31100;
    private const uint WorldLevelBoss = 207004;
    private const uint Reward = 606001;
    private const uint Field = 240111351;

    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public void Dispose() => _metrics.Dispose();

    private async Task<(SCDungeonsFinish Reply, bool LevelDataFollows)> FinishBoss(Player player)
    {
        const EBattleType type = EBattleType.EnmBattleTypeRepeatDungeon;
        player.Dungeons.Enter(WorldLevelBoss, Reward, 1);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = type, BattleFieldId = Field, BattlePlayId = Field }));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleUid = uid, BattleType = type, BattleFieldId = Field }));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleUid = uid, BattleType = type, BattleFieldId = Field, BattlePlayId = Field,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        }).Result);
        player.DrainGameplayChanges();

        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, _metrics);
        await context.RunCommittedAsync(
            () => new HandleDungeonsFinish().OnPacket(context, new CSDungeonsFinish { DungeonsId = WorldLevelBoss, Victory = true }),
            _ => Task.CompletedTask);

        var sent = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            sent.Add(CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)));
        }
        var replyAt = sent.FindIndex(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScDungeonsFinish);
        var levelAt = sent.FindLastIndex(packet => packet.Head.Cmd == (uint)EClientServerCmds.ScPlayerLevelDataNtf);
        return (SCDungeonsFinish.Parser.ParseFrom(sent[replyAt].Body), levelAt > replyAt);
    }

    private Player AtTeamLevel20()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.InstallQuestGates();
        player.TasksBootstrapped = true;
        while (player.Progress.TeamLevel < 20)
            player.GrantTeamExp(player.Progress.TeamExpToNextLevel()!.Value);
        return player;
    }

    [Fact]
    public async Task WorldLevelBossReportsTheWorldLevelItUnlocks()
    {
        var player = AtTeamLevel20();
        var steps = fixture.Data.Tasks.Steps(TaskAssets.QuestMain, WorldLevelTask);
        player.Tasks.Load([(TaskAssets.QuestMain, WorldLevelTask, steps[^1], Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        var (reply, levelDataFollows) = await FinishBoss(player);

        Assert.Equal(0, reply.Result);
        Assert.Equal((1u, 2u), (reply.TeamLvBefore, reply.TeamLvAfter));
        Assert.True(levelDataFollows);
    }

    [Fact]
    public async Task SettlementWithoutTheQuestKeepsTheWorldLevel()
    {
        var (reply, _) = await FinishBoss(AtTeamLevel20());

        Assert.Equal((1u, 1u), (reply.TeamLvBefore, reply.TeamLvAfter));
    }
}
