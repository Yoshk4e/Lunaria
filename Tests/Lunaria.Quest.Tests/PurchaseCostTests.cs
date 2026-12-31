using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class PurchaseCostTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void MixedCostsCombineItemAndExplicitCurrency()
    {
        const uint material = 11201003;
        var currency = fixture.Data.Items.CurrencyItemFor((int)MoneyType.Coins)!.Value;

        var cost = fixture.Data.Items.SplitCosts(
            [new(currency, uint.MaxValue), new(material, 2), new(currency, uint.MaxValue)],
            [((int)MoneyType.Coins, 7)]);

        Assert.Equal(new ItemGrant(material, 2), Assert.Single(cost.Items));
        Assert.Equal(((int)MoneyType.Coins, 2L * uint.MaxValue + 7), Assert.Single(cost.Prices));
    }

    [Fact]
    public void CurrencyOverflowIsRejected()
    {
        var currency = fixture.Data.Items.CurrencyItemFor((int)MoneyType.Coins)!.Value;

        Assert.Throws<OverflowException>(() => fixture.Data.Items.SplitCosts(
            [new(currency, 1)], [((int)MoneyType.Coins, long.MaxValue)]));
    }
}
