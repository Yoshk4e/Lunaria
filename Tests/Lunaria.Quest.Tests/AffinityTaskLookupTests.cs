using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class AffinityTaskLookupTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void PrimaryTaskResolvesItsDateAndCharacter()
    {
        const uint task = 111003;
        var date = Assert.Single(fixture.Data.Affinity.DatesForPrimaryTask(task));

        Assert.Equal(100401u, date.Id);
        Assert.Equal(1004u, date.CharacterId);
        Assert.True(fixture.Data.Affinity.IsDateTask(task));
    }

    [Theory]
    [InlineData(111020u)]
    [InlineData(111021u)]
    [InlineData(111022u)]
    public void SubTasksDoNotBecomePrimaryDates(uint task)
    {
        Assert.True(fixture.Data.Affinity.IsDateTask(task));
        Assert.Empty(fixture.Data.Affinity.DatesForPrimaryTask(task));
    }

    [Fact]
    public void UnknownTasksHaveNoDates()
    {
        Assert.False(fixture.Data.Affinity.IsDateTask(uint.MaxValue));
        Assert.Empty(fixture.Data.Affinity.DatesForPrimaryTask(uint.MaxValue));
    }
}
