using Lunaria.Game.Dungeons;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Implement Overhaul dungeons: 8 bosses (204011 to 204081), 6 difficulties each.</summary>
[Collection("quest-gameplay")]
public sealed class ImplementDungeonDropTests(QuestGameplayFixture fixture)
{
    private const uint Money = 1;
    private const uint Reputation = 770004;
    private const int Rolls = 2000;

    // The set numbers shown by the client for each boss, in dungeon order.
    private static readonly uint[][] Sets = [[13, 6], [10, 11], [2, 8], [1, 7], [14, 3], [4, 5], [9, 12], [16, 15]];

    public static TheoryData<uint, uint> Dungeons()
    {
        var data = new TheoryData<uint, uint>();
        for (var boss = 1u; boss <= 8; boss++)
        for (var difficulty = 1u; difficulty <= 6; difficulty++)
            data.Add(boss, difficulty);
        return data;
    }

    private static uint DropOf(uint boss, uint difficulty) => 337_000 + boss * 10 + difficulty;

    [Theory]
    [MemberData(nameof(Dungeons))]
    public void EveryDifficultyPaysRealPiecesOfTheBossSets(uint boss, uint difficulty)
    {
        var level = difficulty switch { 1 => 20u, 2 => 40u, 3 => 60u, _ => 70u };
        var random = new Random(1);
        var pieces = new HashSet<uint>();

        for (var roll = 0; roll < Rolls; roll++)
        {
            var grants = fixture.Data.DungeonRewards.Roll(DropOf(boss, difficulty), random);
            Assert.Equal(500u, Assert.Single(grants, grant => grant.ItemId == Money).Count);
            Assert.Equal(150u, Assert.Single(grants, grant => grant.ItemId == Reputation).Count);
            var implements = grants.Where(grant => grant.ItemId is not (Money or Reputation)).ToArray();
            Assert.NotEmpty(implements);
            Assert.All(implements, grant => {
                Assert.True(fixture.Data.Equipment.Exists(grant.ItemId), $"{grant.ItemId} is not a piece of equipment");
                Assert.Equal(level, fixture.Data.Equipment.Level(grant.ItemId));
                Assert.Contains(grant.ItemId / 10 % 100, Sets[boss - 1]);
            });
            Assert.Equal(implements.Length, implements.Select(grant => grant.ItemId).Distinct().Count());
            pieces.UnionWith(implements.Select(grant => grant.ItemId));
        }

        // Both sets and all four slots drop.
        Assert.Equal(8, pieces.Select(id => id % 1000).Distinct().Count());
    }

    private uint[] Rarities(uint drop, Random random)
    {
        var counts = new uint[6];
        foreach (var grant in fixture.Data.DungeonRewards.Roll(drop, random).Where(grant => fixture.Data.Equipment.Exists(grant.ItemId)))
            counts[fixture.Data.Equipment.Rare(grant.ItemId)] += grant.Count;
        return counts;
    }

    [Fact]
    public void TheFirstThreeDifficultiesNeverPayAFiveStarPiece()
    {
        var random = new Random(1);
        for (var roll = 0; roll < Rolls; roll++)
        {
            Assert.Equal([0u, 0u, 0u], Rarities(DropOf(1, 1), random)[3..]);
            Assert.Equal([0u, 0u], Rarities(DropOf(1, 2), random)[4..]);
            var third = Rarities(DropOf(1, 3), random);
            Assert.Equal((1u, 0u), (third[4], third[5]));
        }
    }

    [Fact]
    public void DifficultyFourFollowsTheRecordedResults()
    {
        var random = new Random(1);
        var fiveStars = 0;
        for (var roll = 0; roll < Rolls; roll++)
        {
            var counts = Rarities(DropOf(1, 4), random);
            Assert.InRange(counts[5], 0u, 1u);
            Assert.InRange(counts[4], counts[5] == 0 ? 1u : 0u, 1u);
            Assert.InRange(counts[3], 1u, 2u);
            Assert.InRange(counts[1], 1u, 2u);
            if (counts[5] == 1) fiveStars++;
        }

        // 27 of 67 recorded rewards held one.
        Assert.InRange(fiveStars / (double)Rolls, 0.36, 0.44);
    }

    [Theory]
    [InlineData(204011)]
    [InlineData(204014)]
    public void AClaimPutsThePiecesInTheBagAndSendsNoMail(ulong dungeon)
    {
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        var drop = fixture.Data.Dungeons.Dungeon(dungeon)!.RewardDrop[0];

        for (var claim = 0; claim < 3; claim++)
        {
            var now = DateTimeOffset.UtcNow;
            player.Dungeons.LoadPendingRewards([new DungeonPendingReward(dungeon, drop, 1, now.AddDays(1))], now);
            var before = player.Equipment.All.Count;
            var outcome = player.ClaimDungeonReward(dungeon, EnmRewardGetMethod.EnmRewardGetSingle);
            Assert.Equal(0, outcome.Result);
            var pieces = outcome.Items.Where(grant => fixture.Data.Equipment.Exists(grant.ItemId)).Sum(grant => (int)grant.Count);
            Assert.InRange(pieces, 3, 7);
            Assert.True(player.Equipment.All.Count > before);
        }
        Assert.Equal(0, player.Mails.Count);
    }
}
