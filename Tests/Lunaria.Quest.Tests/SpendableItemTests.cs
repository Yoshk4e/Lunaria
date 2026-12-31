using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SpendableItemTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(0L)]
    [InlineData(5000000000L)]
    public void CurrencyUsesTheWallet(long balance)
    {
        var player = new Player(1, fixture.Data);
        var currency = fixture.Data.Items.CurrencyItemFor((int)MoneyType.Coins)!.Value;
        player.Wallet.Load([((int)MoneyType.Coins, balance)]);

        Assert.Equal((ulong)balance, player.SpendableItemCount(currency));
    }

    [Fact]
    public void MaterialsUseBagHoldings()
    {
        const uint material = 11201003;
        var player = new Player(1, fixture.Data);
        Assert.Equal(0, player.Bag.Add(material, 7).Code);

        Assert.Equal(7ul, player.SpendableItemCount(material));
    }

    [Fact]
    public void OwnedMotivesAreNotSpendableStacks()
    {
        const uint motive = 12055002;
        var player = new Player(1, fixture.Data);
        var delivery = player.GrantRewards([new ItemGrant(motive, 1)], EnmItemReason.EnmItemChangeMail);
        Assert.Empty(delivery.Undelivered);
        Assert.Single(player.Motives.All);

        Assert.Equal(1ul, player.OwnedItemCount(motive));
        Assert.Equal(0ul, player.SpendableItemCount(motive));
    }
}
