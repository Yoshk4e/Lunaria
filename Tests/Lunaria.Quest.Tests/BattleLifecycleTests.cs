using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed partial class BattleLifecycleTests(QuestGameplayFixture fixture) : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private BattleLogRepository _reports = null!;
    private readonly GameServerMetrics _metrics = new(
        new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
        new SessionClock(NullLogger<SessionClock>.Instance));

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var factory = new PooledDbContextFactory<GameDbContext>(new DbContextOptionsBuilder<GameDbContext>().UseSqlite(_connection).Options);
        _reports = new(factory);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        db.Accounts.Add(new Account { Id = 1, AccountKey = "battle-exit", Userid = "battle-exit" });
        db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        _metrics.Dispose();
        await _connection.DisposeAsync();
    }

    private Player EnterStoryBattle(EnmGender gender, TimeProvider? time = null)
    {
        var player = new Player(1, fixture.Data, time);
        player.Account.Bind(1, "battle-exit", "battle-exit", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)gender, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Map.Load(205001001001, 0, [], [], (0, 0, 0));
        SetStep(player, 1000176);
        player.GrantStarterState();
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001, BattlePlayId = 100017601
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001
        }));
        return player;
    }

    private static void SetStep(Player player, ulong step) =>
        player.Tasks.Load([(1u, 10001u, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

    private static CSLeaveBattle LeaveReport(Player player)
    {
        var data = player.BattleData.Get(new CSGetBattleDataReq {
            BattleKey = 1, PlayData = new PBBattlePlayData { Type = (uint)EBattleType.EnmBattleTypeBoss, Id = 100017601, AttrIds = { 42011 } }
        });
        Assert.Equal(0, data.Result);
        return new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss,
            BattleFieldId = 1000001, BattlePlayId = 100017601, BattleKey = 1,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess,
            AntiCheatData = { data.Data.Select(row => new PBBattleAntiCheatData { Id = checked((int)row.AttrId), Hash = row.Data }) }
        };
    }

    private NetContext Context(Player player, Channel<byte[]>? outbound = null, AesSession? aes = null) =>
        new(player, null!, new SessionCodec(aes ?? new AesSession(new byte[16])),
            (outbound ?? Channel.CreateUnbounded<byte[]>()).Writer, fixture.Data, _metrics);

    [Theory]
    [InlineData(EnmGender.Male, 1002u)]
    [InlineData(EnmGender.Female, 1001u)]
    public async Task StoryExpiryWaitsForClientPartyRequest(EnmGender gender, uint protagonist)
    {
        var player = EnterStoryBattle(gender);
        var partner = player.ActiveTemporaryTeam!.Members.Single(member => member.CharacterId != protagonist);
        Assert.Equal(0, player.SetCurrentTeamSlot(partner.Slot));
        player.DrainGameplayChanges();
        SetStep(player, 1000189);

        Assert.True(player.ReconcileTemporaryTeam());

        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCCharacterCurTeamRsp or SCTmpCharacterDelNtf);
        var report = LeaveReport(player);
        Assert.Equal(0, player.LeaveBattle(report).Result);
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCCharacterCurTeamRsp or SCTmpCharacterDelNtf);
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = Context(player, outbound, aes);
        var request = new CSSetTmpTeamReq { TeamType = (int)EnmTmpTeamType.None, TeamSrc = new TeamSrc() };
        await context.RunCommittedAsync(() => new HandleCharacterSetTmpTeam().OnPacket(context, request), _ => Task.CompletedTask);

        var transition = new List<CSMsgPkg>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            var packet = CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes));
            if (packet.Head.Cmd is (uint)EClientServerCmds.ScSetTmpTeamRsp or (uint)EClientServerCmds.ScTmpCharacterDelNtf)
                transition.Add(packet);
        }

        Assert.Equal([(uint)EClientServerCmds.ScSetTmpTeamRsp, (uint)EClientServerCmds.ScTmpCharacterDelNtf],
            transition.Select(packet => packet.Head.Cmd));
        var reply = SCSetTmpTeamRsp.Parser.ParseFrom(transition[0].Body);
        Assert.Equal(0, reply.Result);
        Assert.Equal(1u, reply.CurTeam.UsingMemberSlot);
        Assert.Equal(protagonist, Assert.Single(reply.CurTeam.TeamData.MemberData).CharacterId);
        var removal = SCTmpCharacterDelNtf.Parser.ParseFrom(transition[1].Body);
        Assert.Equal(2, removal.List.Count);
        Assert.Contains(partner.InstId, removal.List);
        Assert.Empty(player.TemporaryCharacters());
    }

    [Fact]
    public async Task LeaveReplyPrecedesQueuedChanges()
    {
        var player = EnterStoryBattle(EnmGender.Male);
        var report = LeaveReport(player);
        await _reports.AppendAsync(1, new CSBattleLogReport { BattleUid = report.BattleUid, SegmentId = 1 });
        SetStep(player, 1000189);
        player.DrainGameplayChanges();
        player.GrantRewards([new ItemGrant(1, 42)], EnmItemReason.EnmItemChangeNormal);
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        var context = Context(player, outbound, aes);

        await context.RunCommittedAsync(() => new HandleLeaveBattle(_reports).OnPacket(context, report), saved => Task.CompletedTask);

        Assert.True(outbound.Reader.TryRead(out var bytes));
        using var reader = new FrameReader(new MemoryStream(bytes!));
        var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
        Assert.Equal((uint)EClientServerCmds.ScLeaveBattle, CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes)).Head.Cmd);
        Assert.True(outbound.Reader.TryPeek(out _));
    }
}
