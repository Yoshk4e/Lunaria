using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedCatalogLookupTests(QuestGameplayFixture fixture)
{
    private const uint FirstPoster = 1;
    private const uint SecondPoster = 2;
    private const uint EmptyPoster = 3;

    private static Dictionary<string, T> Empty<T>() => new();

    private WantedAssets Catalog()
    {
        var currency = fixture.Data.Wanted.RunCurrencies.First();
        return new(
            posters: new Dictionary<string, PWantedPosterTable> {
                ["second"] = new() { Id = SecondPoster, CurrencyId = currency },
                ["first"] = new() { Id = FirstPoster, CurrencyId = currency },
                ["empty"] = new() { Id = EmptyPoster, CurrencyId = currency }
            },
            entries: new Dictionary<string, PWantedPosterEntryTable> {
                ["second poster"] = new() { Id = 20, WantedPosterId = SecondPoster, Difficulty = 1 },
                ["hard"] = new() { Id = 30, WantedPosterId = FirstPoster, Difficulty = 2 },
                ["first tie"] = new() { Id = 40, WantedPosterId = FirstPoster, Difficulty = 1 },
                ["second tie"] = new() { Id = 10, WantedPosterId = FirstPoster, Difficulty = 1 }
            },
            processes: new Dictionary<string, PWantedPosterProcessTable> {
                ["step"] = new() { Id = 1, RouteId = 1, StepCount = 1 }
            },
            events: new Dictionary<string, PWantedPosterEventTable> { ["event"] = new() { Id = 1 } },
            roomPoints: Empty<PWPRoomTable>(),
            stepCounts: Empty<PWantedPosterStepCountTable>(),
            npcs: Empty<PWantedPosterNPC>(),
            blesses: new Dictionary<string, PWantedPosterBlessTable> {
                ["last"] = new() { Id = 30 }, ["first"] = new() { Id = 10 }, ["middle"] = new() { Id = 20 }
            },
            bonds: Empty<PWantedPosterBlessBondTable>(),
            relics: new Dictionary<string, PWantedPosterRelicTable> {
                ["last"] = new() { Id = 30 }, ["first"] = new() { Id = 10 }, ["middle"] = new() { Id = 20 }
            },
            creatures: new Dictionary<string, PWantedPosterCreatureTable> {
                ["last"] = new() { Id = 30 }, ["first"] = new() { Id = 10 }, ["middle"] = new() { Id = 20 }
            },
            shops: Empty<PWantedPosterShop>(),
            revives: Empty<PWantedPosterRevive>(),
            adventures: Empty<PWPAdventureTable>(),
            adventureContents: Empty<PWPAdvContentTable>(),
            adventureDialogs: Empty<PWPAdvDialogTable>(),
            adventureOptions: Empty<PWPAdvOptionTable>(),
            config: Empty<PWantedPosterConfig>(),
            effects: Empty<PWantedPosterEffect>(),
            awards: Empty<SWantedPosterAwardTable>(),
            systemDrops: Empty<PDropTableSystem>(),
            items: fixture.Data.Items);
    }

    [Fact]
    public void DifficultySortingKeepsTieOrder()
    {
        var assets = Catalog();

        Assert.Equal([40u, 10u, 30u], assets.EntriesOf(FirstPoster).Select(row => row.Id));
        Assert.Equal([20u], assets.EntriesOf(SecondPoster).Select(row => row.Id));
    }

    [Fact]
    public void PostersOnlyIncludeThoseWithEntries()
    {
        Assert.Equal([FirstPoster, SecondPoster], Catalog().AllPosters);
    }

    [Fact]
    public void MissingEntryGroupsStayEmpty()
    {
        var assets = Catalog();

        Assert.Empty(assets.EntriesOf(EmptyPoster));
        Assert.Empty(assets.EntriesOf(uint.MaxValue));
    }

    [Fact]
    public void RewardCatalogsStayInIdOrder()
    {
        var assets = Catalog();

        Assert.Equal([10u, 20u, 30u], assets.AllBlesses.Select(row => row.Id));
        Assert.Equal([10u, 20u, 30u], assets.AllRelics.Select(row => row.Id));
        Assert.Equal([10u, 20u, 30u], assets.AllCreatures.Select(row => row.Id));
    }

    [Fact]
    public void CatalogListsAreReused()
    {
        var assets = Catalog();

        Assert.Same(assets.AllPosters, assets.AllPosters);
        Assert.Same(assets.AllBlesses, assets.AllBlesses);
        Assert.Same(assets.AllRelics, assets.AllRelics);
        Assert.Same(assets.AllCreatures, assets.AllCreatures);
        Assert.Same(assets.EntriesOf(FirstPoster), assets.EntriesOf(FirstPoster));
    }

    [Fact]
    public void CatalogListsAreReadOnly()
    {
        var assets = Catalog();

        Assert.Throws<NotSupportedException>(() => ((IList<uint>)assets.AllPosters).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PWantedPosterBlessTable>)assets.AllBlesses).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PWantedPosterRelicTable>)assets.AllRelics).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PWantedPosterCreatureTable>)assets.AllCreatures).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PWantedPosterEntryTable>)assets.EntriesOf(FirstPoster)).Clear());
    }

    [Fact]
    public void BundledCatalogsKeepTheirRows()
    {
        var assets = fixture.Data.Wanted;

        Assert.NotEmpty(assets.AllBlesses);
        Assert.NotEmpty(assets.AllRelics);
        Assert.NotEmpty(assets.AllCreatures);
        Assert.All(assets.AllBlesses, row => Assert.Same(row, assets.Bless(row.Id)));
        Assert.All(assets.AllRelics, row => Assert.Same(row, assets.Relic(row.Id)));
        Assert.All(assets.AllCreatures, row => Assert.Same(row, assets.Creature(row.Id)));
        foreach (var poster in assets.AllPosters)
        {
            var entries = assets.EntriesOf(poster);
            Assert.NotEmpty(entries);
            Assert.Equal(entries.OrderBy(row => row.Difficulty), entries);
            Assert.All(entries, row => {
                Assert.Equal(poster, row.WantedPosterId);
                Assert.Same(row, assets.Entry(row.Id));
            });
        }
    }
}
