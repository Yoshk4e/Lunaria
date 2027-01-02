using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class HouseRentPolicyTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void IndependentSchedule_PreservesPartialIntervals_AndRejectsClockRollback()
    {
        var houses = new HouseManager(fixture.Data);
        var id = fixture.Data.Houses.All.First(row => fixture.Data.Houses.IncomePerMinute(row.Id, 1) % 2 == 1).Id;
        var start = new DateTimeOffset(2026, 9, 25, 0, 0, 0, TimeSpan.Zero);
        houses.MarkBought(id, start);
        var rate = fixture.Data.Houses.IncomePerMinute(id, 1);
        Assert.Equal(rate * 59 / 60, houses.AccruedIncome(id, start.AddSeconds(59)));
        Assert.Equal(rate * 3 / 2, houses.AccruedIncome(id, start.AddSeconds(90)));
        houses.MarkIncomeClaimed(start.AddSeconds(90));
        Assert.Equal((rate + 1) / 2, houses.AccruedIncome(id, start.AddSeconds(120)));
        houses.MarkIncomeClaimed(start.AddSeconds(10));
        Assert.Equal(start.AddSeconds(90).ToUnixTimeSeconds(), houses.System.LastClaimTime);
        Assert.Equal((rate + 1) / 2, houses.AccruedIncome(id, start.AddSeconds(120)));
        var limit = fixture.Data.Houses.IncomeLimitSeconds;
        Assert.Equal((rate * limit + 30) / 60, houses.AccruedIncome(id, start.AddSeconds(91 + limit)));
    }
}
