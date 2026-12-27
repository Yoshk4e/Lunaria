using Lunaria.Game.Gacha;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class GachaSoftPityTests(QuestGameplayFixture fixture)
{
    private const uint StandardCharacters = 1001;
    private const uint StandardMotives = 1002;
    private const uint LimitedCharacters = 2001;
    private const uint LimitedMotives = 3001;
    private const uint Beginner = 4001;
    private static readonly DateTimeOffset Open = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private GachaRules Rules(uint pool) => fixture.Data.Gacha.Get(pool)!.Rules;

    [Theory]
    [InlineData(StandardCharacters, 80, 79, 3580)]
    [InlineData(StandardMotives, 80, 79, 3580)]
    [InlineData(LimitedCharacters, 40, 99, 3000)]
    [InlineData(LimitedMotives, 40, 79, 1440)]
    public void RateClimbsFromThe66thDrawToThePublishedPeak(uint pool, uint baseRate, uint peakDraw, uint peakRate)
    {
        var rates = Enumerable.Range(1, (int)peakDraw).Select(draw => Rules(pool).GuaranteedFiveStarRateAt((uint)draw - 1)).ToArray();

        Assert.All(rates.Take(65), rate => Assert.Equal(baseRate, rate));
        Assert.All(rates.Skip(65).Zip(rates.Skip(64)), pair => Assert.True(pair.First > pair.Second));
        Assert.Equal(peakRate, rates[^1]);
    }

    [Theory]
    [InlineData(StandardCharacters, 1.8)]
    [InlineData(StandardMotives, 1.8)]
    [InlineData(LimitedCharacters, 1.4)]
    [InlineData(LimitedMotives, 1.5)]
    [InlineData(Beginner, 2.4)]
    public void OverallRateMatchesTheBannerDetails(uint pool, double published)
    {
        var rules = Rules(pool);
        double reached = 1, averageDraws = 0;
        for (var progress = 0u; progress < rules.Guarantee; progress++)
        {
            averageDraws += reached;
            reached *= 1 - rules.GuaranteedFiveStarRateAt(progress) / (double)GachaAssets.RateScale;
        }

        Assert.Equal(published, 100 / averageDraws, tolerance: 0.03);
    }

    [Theory]
    [InlineData(2999, Rarity.FiveStar, true)]
    [InlineData(3000, Rarity.FiveStar, false)]
    [InlineData(3039, Rarity.FiveStar, false)]
    [InlineData(3040, Rarity.FourStar, false)]
    public void OnlyTheFeaturedCharacterRises(int roll, Rarity rarity, bool featured)
    {
        var outcome = Assert.Single(ManagerAt(98).Pull(LimitedCharacters, multi: false, Open, new FixedRoll(roll)));

        Assert.Equal(rarity, outcome.Rarity);
        if (rarity == Rarity.FiveStar) Assert.Equal(featured, outcome.IsFeatured);
    }

    [Fact]
    public void StandardCharacterKeepsTheFeaturedCount()
    {
        var gacha = ManagerAt(98);
        gacha.Pull(LimitedCharacters, multi: false, Open, new FixedRoll(3000));
        Assert.Equal(99u, gacha.Pity(GachaFamily.LimitedCharacter).SinceFeaturedFive);

        var guaranteed = Assert.Single(gacha.Pull(LimitedCharacters, multi: false, Open, new FixedRoll(GachaAssets.RateScale - 1)));

        Assert.True(guaranteed is { Rarity: Rarity.FiveStar, IsFeatured: true });
        Assert.Equal(0u, gacha.Pity(GachaFamily.LimitedCharacter).SinceFeaturedFive);
    }

    private GachaManager ManagerAt(uint sinceFeatured)
    {
        var gacha = new GachaManager(fixture.Data.Gacha);
        gacha.Load(new GachaSave([], [new GachaPityState(GachaFamily.LimitedCharacter, sinceFeatured, sinceFeatured)],
            false, false, new Dictionary<uint, uint>()));
        return gacha;
    }

    /// <summary>Returns the roll for the rarity, then the first item of the pool.</summary>
    private sealed class FixedRoll(int roll) : Random
    {
        public override int Next(int maxValue) => maxValue == GachaAssets.RateScale ? roll : 0;
    }
}
