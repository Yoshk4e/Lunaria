using System.Globalization;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class DispatchOutputLookupTests(QuestGameplayFixture fixture)
{
    private const uint Character = 1001, Item = 21100008;

    private static List<string> Values(uint amount) => [Item.ToString(CultureInfo.InvariantCulture),
        amount.ToString(CultureInfo.InvariantCulture), "0", "0", "60"];

    private static PHouseGlobalEffectTable Row(uint id = 1) => new() {
        Id = id, CharaId = Character, Condition = ["1", "1", "01", "2"],
        EffectType = HouseEffectCondition.BuildingCategory, EffectTargetType = HouseEffectTarget.TimedItemOutput,
        EffectValue1 = Values(1), EffectValue2 = Values(2), EffectValue3 = Values(3), EffectValue4 = Values(4), EffectValue5 = Values(5)
    };

    private static PHouseTable Building(int category = 1) => new() { HouseType = HouseType.Intel, IntelBuildType = category };
    private HouseTimedOutputAssets Catalog() => new([Row()], fixture.Data.Items);

    [Theory]
    [InlineData(0u, 1u)]
    [InlineData(19u, 1u)]
    [InlineData(20u, 2u)]
    [InlineData(39u, 2u)]
    [InlineData(40u, 3u)]
    [InlineData(59u, 3u)]
    [InlineData(60u, 4u)]
    [InlineData(79u, 4u)]
    [InlineData(80u, 5u)]
    [InlineData(uint.MaxValue, 5u)]
    public void LevelBoundariesSelectTheCorrectTier(uint level, uint amount)
    {
        Assert.Equal(amount, Assert.Single(Catalog().For(Building(), Character, level)).Amount);
    }

    [Fact]
    public void ConditionsDoNotDuplicateOrReorderEffects()
    {
        var catalog = new HouseTimedOutputAssets([Row(2), Row(1)], fixture.Data.Items);

        Assert.Equal([2u, 1u], catalog.For(Building(), Character, 1).Select(row => row.EffectId));
        Assert.Equal([2u, 1u], catalog.For(Building(2), Character, 1).Select(row => row.EffectId));
    }

    [Fact]
    public void CategoryConditionsKeepExactTextMatching()
    {
        var catalog = new HouseTimedOutputAssets([Row() with { Condition = ["01"] }], fixture.Data.Items);

        Assert.Empty(catalog.For(Building(1), Character, 1));
    }

    [Fact]
    public void NonIntelHousesHaveNoTimedOutputs()
    {
        Assert.Empty(Catalog().For(Building() with { HouseType = HouseType.Central }, Character, 80));
    }

    [Fact]
    public void UnknownCharactersAndCategoriesHaveNoOutputs()
    {
        var catalog = Catalog();

        Assert.Empty(catalog.For(Building(), uint.MaxValue, 1));
        Assert.Empty(catalog.For(Building(99), Character, 1));
    }

    [Fact]
    public void CachedOutputListsAreReadOnly()
    {
        var catalog = Catalog();
        var outputs = catalog.For(Building(), Character, 20);

        Assert.Same(outputs, catalog.For(Building(), Character, 39));
        Assert.Throws<NotSupportedException>(() => ((IList<HouseTimedOutput>)outputs).Clear());
    }

    [Fact]
    public void EveryTierStillGetsValidated()
    {
        var row = Row() with { EffectValue5 = [] };
        var error = Assert.Throws<ResourceException>(() => new HouseTimedOutputAssets([row], fixture.Data.Items));

        Assert.Equal("P_HouseGlobalEffectTable.json", error.Path);
    }

    [Fact]
    public void NativeDispatchOutputsKeepTheirValues()
    {
        var house = fixture.Data.Houses.Get(100100216)!;
        var output = Assert.Single(fixture.Data.HouseDispatch.TimedOutputs(house, Character, 1));

        Assert.Equal(new HouseTimedOutput(30102025, Item, 2, 0, 0, 60), output);
    }
}
