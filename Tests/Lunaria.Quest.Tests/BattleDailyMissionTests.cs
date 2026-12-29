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
    private const uint BattleDamageGoal = 40108;
    private const uint CumulativeDamageGoal = 40109;
    private const ulong Enemy = 900;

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
        EnterExposeBattle(player);
        return player;
    }

    private static void EnterExposeBattle(Player player)
    {
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field, BattlePlayId = Field
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field
        }));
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

    [Fact]
    public async Task CombatActionsCountInTheFinalDrain()
    {
        const uint parryGoal = 40103;
        const uint stunGoal = 40105;
        const uint dodgeGoal = 40106;
        const uint reactionGoal = 40107;
        const ulong enemy = 900;
        var player = StartExposeBattle();
        var battle = player.CurrentBattle!.Uid;
        var actor = player.CurrentTeamMembers().First();
        Leave(player, EBattleResultType.EnmBattleResultTypeSuccess);

        var report = new CSBattleLogReport { BattleUid = battle, SegmentId = 1, StartFrame = 1, EndFrame = 1 };
        report.Events.AddRange(new PBBattleEvent[] {
            new() { FrameId = 1, SeqInFrame = 1, ParrySuccess = new() { InstId = actor } },
            new() { FrameId = 1, SeqInFrame = 2, PerfectDodge = new() { InstId = actor, TargetInstId = enemy } },
            new() { FrameId = 1, SeqInFrame = 3, StunTriggered = new() { InstId = actor, TargetInstId = enemy } },
            new() { FrameId = 1, SeqInFrame = 4, ElementReaction = new() { InstId = actor, TargetInstId = enemy } },
            new() { FrameId = 1, SeqInFrame = 5, ParryStreakReached = new() { InstId = actor, Count = 5 } },
            new() { FrameId = 1, SeqInFrame = 6, ParrySuccess = new() { InstId = enemy } }
        });

        Assert.Equal(0, await Send(player, report));
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate, await Send(player, report.Clone()));

        var achievements = player.AchievementData().AchievementList;
        foreach (var goal in new[] { parryGoal, stunGoal, dodgeGoal, reactionGoal })
            Assert.Equal(1ul, Assert.Single(achievements, row => row.AchievementId == goal).Progress);
    }

    [Fact]
    public async Task MonsterKillsMatchListedArchetypes()
    {
        const uint monsterGoal = 40322;
        const int firstArchetype = 35004;
        const int secondArchetype = 35003;
        const int otherArchetype = 35001;
        var player = StartExposeBattle();
        var actor = player.CurrentTeamMembers().First();
        var report = new CSBattleLogReport { BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 1, EndFrame = 1 };
        var deaths = new PBPawnDeathEvent[] {
            new() { InstId = 901, KillerInstId = actor, CharacterId = firstArchetype },
            new() { InstId = 902, KillerInstId = actor, CharacterId = secondArchetype },
            new() { InstId = 903, KillerInstId = actor, CharacterId = otherArchetype },
            new() { InstId = 904, KillerInstId = 903, CharacterId = firstArchetype }
        };
        report.Events.AddRange(deaths.Select((death, index) => new PBBattleEvent {
            FrameId = 1, SeqInFrame = index + 1, PawnDeath = death
        }));

        Assert.Equal(0, await Send(player, report));

        var achieved = Assert.Single(player.AchievementData().AchievementList, row => row.AchievementId == monsterGoal);
        Assert.Equal(2ul, achieved.Progress);
    }

    [Fact]
    public async Task DamageGoalUsesOneBattleThroughFinalDrain()
    {
        var player = StartExposeBattle();
        var firstBattle = player.CurrentBattle!.Uid;
        var member = player.CurrentTeamMembers().First();
        const ulong partialDamage = 60 * BattleDamageRule.UnitsPerPoint;
        const ulong remainingDamage = 40 * BattleDamageRule.UnitsPerPoint;

        Assert.Equal(0, await Send(player, DamageSegment(firstBattle, 1, member, Enemy, partialDamage)));
        Leave(player, EBattleResultType.EnmBattleResultTypeSuccess);
        EnterExposeBattle(player);
        Assert.Equal(0, await Send(player, DamageSegment(player.CurrentBattle!.Uid, 1, member, Enemy, partialDamage)));
        Assert.Equal(0ul, AchievementProgress(player, BattleDamageGoal));

        Assert.Equal(0, await Send(player, DamageSegment(firstBattle, 2, member, Enemy, remainingDamage)));

        Assert.Equal(160ul, AchievementProgress(player, CumulativeDamageGoal));
        Assert.Contains(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            completed => completed.AchievementId == BattleDamageGoal);
    }

    [Fact]
    public async Task CumulativeDamagePreservesFractionalPoints()
    {
        var player = StartExposeBattle();
        var battle = player.CurrentBattle!.Uid;
        var member = player.CurrentTeamMembers().First();
        const ulong halfPoint = BattleDamageRule.UnitsPerPoint / 2;

        Assert.Equal(0, await Send(player, DamageSegment(battle, 1, member, Enemy, halfPoint)));
        Assert.Equal(0ul, AchievementProgress(player, CumulativeDamageGoal));
        player.GlobalEvents.Load(player.GlobalEvents.Save);

        var segment = DamageSegment(battle, 2, member, Enemy, BattleDamageRule.UnitsPerPoint + halfPoint);
        Assert.Equal(0, await Send(player, segment));
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate, await Send(player, segment.Clone()));
        Assert.Equal(2ul, AchievementProgress(player, CumulativeDamageGoal));
    }

    [Fact]
    public async Task DamageGoalsIgnoreHitsOnThePlayersTeam()
    {
        var player = StartExposeBattle();
        var battle = player.CurrentBattle!.Uid;
        var member = player.CurrentTeamMembers().First();
        const ulong damage = 200 * BattleDamageRule.UnitsPerPoint;

        Assert.Equal(0, await Send(player, DamageSegment(battle, 1, member, member, damage)));
        Assert.Equal(0, await Send(player, DamageSegment(battle, 2, Enemy, member, damage)));

        Assert.Equal(0ul, AchievementProgress(player, CumulativeDamageGoal));
        Assert.Equal(0ul, AchievementProgress(player, BattleDamageGoal));
    }

    private static CSBattleLogReport DamageSegment(ulong battle, uint segment, ulong attacker, ulong target, ulong damage) => new() {
        BattleUid = battle, SegmentId = segment, StartFrame = segment, EndFrame = segment,
        Events = { new PBBattleEvent {
            FrameId = segment, SeqInFrame = 1,
            AttackHit = new PBAttackHitEvent { InstId = attacker, TargetInstIds = { target }, DamageValue = damage }
        } }
    };

    private static ulong AchievementProgress(Player player, uint goal) =>
        Assert.Single(player.AchievementData().AchievementList, row => row.AchievementId == goal).Progress;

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
