using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BattleDailyMissionTests(QuestGameplayFixture fixture) : IAsyncLifetime
{
    private const uint Field = 100100201;
    private const uint UltimateMission = 3;
    private const uint ExposeMission = 10;
    private const uint Skill = 3;
    private const uint Ultimate = 8;

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private HandleBattleReports _handler = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var factory = new PooledDbContextFactory<GameDbContext>(
            new DbContextOptionsBuilder<GameDbContext>().UseSqlite(_connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        db.Accounts.Add(new Account { Id = 1, AccountKey = "daily", Userid = "daily" });
        db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
        await db.SaveChangesAsync();
        _handler = new(new BattleLogRepository(factory), NullLogger<HandleBattleReports>.Instance);
    }

    public Task DisposeAsync() => _connection.DisposeAsync().AsTask();

    private Player StartExposeBattle()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "partner", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Map.Load(100001001001, 0, [], [], (152669, 38242, 32211));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field, BattlePlayId = Field
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field
        }));
        return player;
    }

    private static void Leave(Player player, EBattleResultType result) => Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
        BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose,
        BattleFieldId = Field, BattlePlayId = Field, BattleResult = result,
        BattleEndInfo = new BattleEndInfo { BlockId = 100001001002, Vector3 = new Vector3Int { X = 152700, Y = 38300, Z = 32211 } }
    }).Result);

    private static uint Progress(Player player, uint mission) =>
        player.DailyMissionData().MissionListData.MissionItems.SingleOrDefault(entry => entry.MissionId == mission)?.Progress ?? 0;

    private static CSBattleLogReport Segment(ulong battle, uint id, ulong caster, params uint[] skillTypes)
    {
        var report = new CSBattleLogReport { BattleUid = battle, SegmentId = id, StartFrame = 1, EndFrame = 10 };
        report.Events.Add(skillTypes.Select((type, index) => new PBBattleEvent {
            FrameId = 1, SeqInFrame = index + 1,
            SkillCast = new PBSkillCastEvent { InstId = caster, CharacterId = 1001, SkillId = 10013001, SkillType = type }
        }));
        return report;
    }

    private async Task<int> Send(Player player, CSBattleLogReport report) =>
        (await _handler.Receive(new NetContext(player, null!, null!, null!, fixture.Data, null!), report)).Ret;

    [Fact]
    public void ExposeVictoryCountsOnce()
    {
        var player = StartExposeBattle();
        Leave(player, EBattleResultType.EnmBattleResultTypeSuccess);
        Assert.Equal(1u, Progress(player, ExposeMission));
        Assert.Contains(player.DrainGameplayChanges(), change => change is SCDailyMissionNtf);
    }

    [Fact]
    public void ExposeDefeatDoesNotCount()
    {
        var player = StartExposeBattle();
        Leave(player, EBattleResultType.EnmBattleResultTypeDeadFail);
        Assert.Equal(0u, Progress(player, ExposeMission));
    }

    [Fact]
    public async Task OnlyTheTeamsUltimatesCount()
    {
        var player = StartExposeBattle();
        var (battle, member) = (player.CurrentBattle!.Uid, player.CurrentTeamMembers().First());

        Assert.Equal(0, await Send(player, Segment(battle, 1, member, Ultimate, Skill, Ultimate)));
        Assert.Equal(2u, Progress(player, UltimateMission));
        Assert.Equal(0, await Send(player, Segment(battle, 2, caster: 999, Ultimate)));
        Assert.Equal(2u, Progress(player, UltimateMission));
    }

    [Fact]
    public async Task ResentSegmentCountsOnce()
    {
        var player = StartExposeBattle();
        var report = Segment(player.CurrentBattle!.Uid, 1, player.CurrentTeamMembers().First(), Ultimate);

        Assert.Equal(0, await Send(player, report));
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate, await Send(player, report.Clone()));
        Assert.Equal(1u, Progress(player, UltimateMission));
    }

    [Theory]
    [InlineData("0", "8", 1509, 8, true)]
    [InlineData("0", "8", 1509, 3, false)]
    [InlineData("1001,1002", "8", 1002, 8, true)]
    [InlineData("1001,1002", "8", 1003, 8, false)]
    [InlineData("1501", "15013001", 1501, 15013001, true)]
    public void SkillRulesMatchCharacterAndSkill(string characters, string skills, uint character, uint skill, bool matches) =>
        Assert.Equal(matches, UnlockAssets.MatchesSkill(
            new(GlobalEventSub.BattleCastSkill, 1, [characters, skills]), character, skill));
}
