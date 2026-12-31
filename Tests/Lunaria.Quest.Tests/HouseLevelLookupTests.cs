using Lunaria.Game.Player;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class HouseLevelLookupTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void HouseLevelsFollowTheirConfiguredGroup()
    {
        var houses = fixture.Data.Houses;

        foreach (var house in houses.All.Where(row => row.LevelGroup != 0))
            for (uint level = 1; level <= houses.MaxLevel(house.LevelGroup); level++)
                Assert.Same(houses.Level(house.LevelGroup, level), houses.LevelForHouse(house.Id, level));
    }

    [Fact]
    public void MissingHouseLevelsReturnNoRow()
    {
        var houses = fixture.Data.Houses;
        var house = houses.All.First(row => row.LevelGroup != 0);

        Assert.Null(houses.LevelForHouse(uint.MaxValue, 1));
        Assert.Null(houses.LevelForHouse(house.Id, 0));
        Assert.Null(houses.LevelForHouse(house.Id, houses.MaxLevel(house.LevelGroup) + 1));
    }

    [Fact]
    public void SurroundHousesKeepTheirBaseValues()
    {
        var houses = fixture.Data.Houses;
        var surrounds = houses.All.Where(row => row.HouseType == HouseType.Surround).ToArray();
        Assert.NotEmpty(surrounds);

        foreach (var house in surrounds)
        {
            Assert.Null(houses.LevelForHouse(house.Id, 1));
            Assert.Equal(house.BaseIncome, houses.IncomePerMinute(house.Id, 1));
            Assert.Equal(house.Attribute, houses.Attributes(house.Id, 1));
        }
    }

    [Fact]
    public void UpgradeCostUsesTheCurrentLevel()
    {
        const uint house = 100100201;
        var player = new Player(1, fixture.Data);
        var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        player.Houses.MarkBought(house, now);

        Assert.Equal(5000u, player.Houses.UpgradeCost(house));

        player.Houses.MarkUpgraded(house, now);

        Assert.Equal(10000u, player.Houses.UpgradeCost(house));
    }
}
