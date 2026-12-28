using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SelectableRewardCrateTests(QuestGameplayFixture fixture)
{
    private const uint CharacterCrate = 60200001;
    private const uint MaterialCrate = 60200003;
    private const uint CurrencyCrate = 60200009;
    private const uint FirstMaterial = 12350001;
    private const uint SecondMaterial = 12350002;
    private const uint CharacterCard = 11051505;

    [Fact]
    public void BulkRedemptionGrantsTheTableQuantityPerChoicePerCrate()
    {
        var player = PlayerWithCrates(MaterialCrate, 4);

        var result = player.UseItem(MaterialCrate, 3, [SecondMaterial, FirstMaterial]);

        Assert.Equal(new Player.ItemUseOutcome(0, 3, 1), result);
        Assert.Equal(1u, player.Bag.CountOf(MaterialCrate));
        Assert.Equal(30u, player.Bag.CountOf(FirstMaterial));
        Assert.Equal(30u, player.Bag.CountOf(SecondMaterial));
        Assert.Equal(0u, player.Bag.CountOf(12350003));
        var display = Assert.Single(player.DrainGameplayChanges().OfType<SCAwardShowNtf>());
        Assert.Equal(EnmItemReason.EnmItemChangeUse, display.Source);
        Assert.Equal(new[] { (FirstMaterial, 30u), (SecondMaterial, 30u) },
            display.Items.OrderBy(item => item.ItemId).Select(item => (item.ItemId, item.ItemCount)));
    }

    [Theory]
    [InlineData(FirstMaterial, FirstMaterial)]
    [InlineData(FirstMaterial, CharacterCard)]
    [InlineData(FirstMaterial, (ulong)uint.MaxValue + 1 + SecondMaterial)]
    public void InvalidChoicesLeaveTheCratesAndRewardsUntouched(uint first, ulong second)
    {
        var player = PlayerWithCrates(MaterialCrate, 3);

        var result = player.UseItem(MaterialCrate, 2, [first, second]);

        Assert.Equal(new Player.ItemUseOutcome((int)EnmTextCode.EnmTextInvalidArgs, 0, 3), result);
        Assert.Equal(3u, player.Bag.CountOf(MaterialCrate));
        Assert.Equal(0u, player.Bag.CountOf(FirstMaterial));
        Assert.Equal(0u, player.Bag.CountOf(SecondMaterial));
        Assert.Empty(player.DrainGameplayChanges().OfType<SCAwardShowNtf>());
    }

    [Fact]
    public void RedemptionRequiresTheFullSelectionAndRequestedStack()
    {
        var player = PlayerWithCrates(MaterialCrate, 1);
        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, player.UseItem(MaterialCrate, 1, [FirstMaterial]).Code);
        Assert.Equal((int)EnmTextCode.EnmTextItemNotEnough,
            player.UseItem(MaterialCrate, 2, [FirstMaterial, SecondMaterial]).Code);
        Assert.Equal((int)EnmTextCode.EnmTextItemNotEnough,
            player.UseItem(MaterialCrate, 1, [FirstMaterial, SecondMaterial], uint.MaxValue).Code);
        Assert.Equal(1u, player.Bag.CountOf(MaterialCrate));
        Assert.Equal(0u, player.Bag.CountOf(FirstMaterial));
        Assert.Equal(0u, player.Bag.CountOf(SecondMaterial));
    }

    [Fact]
    public void CharacterCrateUsesItsSingleCrateLimitAndUnlocksTheChosenCharacter()
    {
        var player = PlayerWithCrates(CharacterCrate, 2);
        Assert.Equal((int)EnmTextCode.EnmTextItemUseTooMuch, player.UseItem(CharacterCrate, 2, [CharacterCard]).Code);
        Assert.Equal(2u, player.Bag.CountOf(CharacterCrate));

        var result = player.UseItem(CharacterCrate, 1, [CharacterCard]);

        Assert.Equal(new Player.ItemUseOutcome(0, 1, 1), result);
        Assert.Contains(player.Characters.All, character => character.CharacterId == 1505);
        Assert.Equal(0u, player.Bag.CountOf(CharacterCard));
        var display = Assert.Single(player.DrainGameplayChanges().OfType<SCPreciousAwardShowNtf>());
        Assert.Equal(CharacterCard, Assert.Single(display.Items).ItemId);
    }

    [Fact]
    public void CurrencyChoiceCreditsTheWallet()
    {
        var player = PlayerWithCrates(CurrencyCrate, 2);
        var coins = (int)MoneyType.Coins;
        var before = player.Wallet.Balance(coins);

        var result = player.UseItem(CurrencyCrate, 2, [1]);

        Assert.Equal(new Player.ItemUseOutcome(0, 2, 0), result);
        Assert.Equal(before + 40_000L, player.Wallet.Balance(coins));
        Assert.Equal(0u, player.Bag.CountOf(1));
        Assert.Equal(before + 40_000L, Assert.Single(player.DrainGameplayChanges().OfType<SCMoneyUpdate>()).Amount);
    }

    private Player PlayerWithCrates(uint crate, uint count)
    {
        var player = new Player(1, fixture.Data);
        player.Bag.Add(crate, count);
        return player;
    }
}
