using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CharacterLevelUpTests(QuestGameplayFixture fixture)
{
    private const uint PurpleBook = 11201003;

    private (Player Player, ulong InstId) Fresh(long coins, uint books)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Wallet.Debit(player.Wallet.CoinMoneyType, player.Wallet.Coin);
        player.Wallet.Credit(player.Wallet.CoinMoneyType, coins);
        player.Bag.Add(PurpleBook, books);
        return (player, player.Characters.All[0].InstId);
    }

    [Fact]
    public void OneBookPaysFiveLevelsAndTheirCoins()
    {
        var (player, id) = Fresh(coins: 5000, books: 2);

        var result = player.LevelUpCharacter(id, [new ItemGrant(PurpleBook, 1)]);

        Assert.Equal(0, result.Code);
        Assert.Equal(6u, player.Characters.Get(id)!.Level);
        Assert.Equal(1000u, player.Characters.Get(id)!.Exp);
        Assert.Equal(5000 - 2160, player.Wallet.Coin);
        Assert.Equal(1u, player.Bag.CountOf(PurpleBook));
        Assert.Empty(result.Recycle);
    }

    [Theory]
    [InlineData(11201001u, 2_000u)]
    [InlineData(11201002u, 5_000u)]
    [InlineData(11201003u, 10_000u)]
    [InlineData(11201004u, 20_000u)]
    public void EveryClientBookGivesItsExperience(uint book, uint exp)
    {
        var (player, id) = Fresh(coins: 1_000_000, books: 0);
        player.Bag.Add(book, 1);
        var characterId = player.Characters.Get(id)!.CharacterId;

        var result = player.LevelUpCharacter(id, [new ItemGrant(book, 1)]);

        Assert.Equal(0, result.Code);
        var after = player.Characters.Get(id)!;
        var gained = Enumerable.Range(1, (int)after.Level - 1)
            .Sum(level => (long)fixture.Data.Characters.LevelCost(characterId, (uint)level).MaxExp) + after.Exp;
        Assert.Equal(exp, gained);
        Assert.Equal(0u, player.Bag.CountOf(book));
    }

    [Fact]
    public void MissingCoinsLeaveEverythingUntouched()
    {
        var (player, id) = Fresh(coins: 2159, books: 1);

        var result = player.LevelUpCharacter(id, [new ItemGrant(PurpleBook, 1)]);

        Assert.Equal((int)EnmTextCode.EnmTextCharacterLevelUpCostMoneyFailed, result.Code);
        Assert.Equal(1u, player.Characters.Get(id)!.Level);
        Assert.Equal(2159, player.Wallet.Coin);
        Assert.Equal(1u, player.Bag.CountOf(PurpleBook));
    }

    [Fact]
    public void ExperiencePastTheCapComesBackAsItems()
    {
        var (player, id) = Fresh(coins: 10_000_000, books: 100);
        var cap = player.Characters.LevelCap(id);
        var characterId = player.Characters.Get(id)!.CharacterId;
        var needed = Enumerable.Range(1, (int)cap - 1)
            .Sum(level => (long)fixture.Data.Characters.LevelCost(characterId, (uint)level).MaxExp);

        var result = player.LevelUpCharacter(id, [new ItemGrant(PurpleBook, 100)]);

        Assert.Equal(0, result.Code);
        Assert.Equal(cap, player.Characters.Get(id)!.Level);
        var returned = result.Recycle.Sum(grant => (long)fixture.Data.Items.ExpOf(grant.ItemId)!.Value * grant.Count);
        var smallest = result.Recycle.Min(grant => (long)fixture.Data.Items.ExpOf(grant.ItemId)!.Value);
        Assert.InRange(returned - (1_000_000 - needed), 0, smallest - 1);
        Assert.All(result.Recycle, grant => Assert.Equal(grant.Count, player.Bag.CountOf(grant.ItemId)));
    }
}
