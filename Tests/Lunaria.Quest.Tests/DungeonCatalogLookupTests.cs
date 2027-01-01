using System.Text.Json;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class DungeonCatalogLookupTests(QuestGameplayFixture fixture)
{
    private const ulong WideDungeon = (ulong)uint.MaxValue + 10;
    private const ulong WideMap = (ulong)uint.MaxValue + 20;

    private DungeonAssets Catalog() => new(
        dungeons: new Dictionary<string, PRepeatableDungeonsTable> {
            ["last"] = new() { Id = WideDungeon, DungeonTypeId = 20, DungeonGroupId = 4, MapId = WideMap },
            ["middle"] = new() { Id = 20, DungeonTypeId = 10, DungeonGroupId = 2, MapId = WideMap },
            ["first"] = new() { Id = 10, DungeonTypeId = 10, DungeonGroupId = 2, MapId = 0 }
        },
        types: new Dictionary<string, PDungeonsTypeTable> {
            ["last"] = new() { Id = 20 }, ["first"] = new() { Id = 10 }
        },
        hordes: new Dictionary<string, PHordeTable>(),
        battles: new Dictionary<string, CRepeatableDungeonsBattleTable>(),
        groups: new Dictionary<string, PRepeatableDungeonsGroupTable> {
            ["last"] = new() { Id = 4 }, ["first"] = new() { Id = 2 }
        },
        rewards: fixture.Data.DungeonRewards);

    [Fact]
    public void CatalogsKeepAscendingIdOrder()
    {
        var assets = Catalog();

        Assert.Equal([10UL, 20UL, WideDungeon], assets.Dungeons.Select(row => row.Id));
        Assert.Equal([10u, 20u], assets.TypeInstances.Select(row => row.Id));
        Assert.Equal([2u, 4u], assets.Groups.Select(row => row.Id));
    }

    [Fact]
    public void CatalogListsAreCachedAndReadOnly()
    {
        var assets = Catalog();

        Assert.Same(assets.Dungeons, assets.Dungeons);
        Assert.Same(assets.TypeInstances, assets.TypeInstances);
        Assert.Same(assets.Groups, assets.Groups);
        Assert.Throws<NotSupportedException>(() => ((IList<PRepeatableDungeonsTable>)assets.Dungeons).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PDungeonsTypeTable>)assets.TypeInstances).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PRepeatableDungeonsGroupTable>)assets.Groups).Clear());
    }

    [Fact]
    public void MapIndexKeepsSharedWideAndZeroIds()
    {
        var assets = Catalog();

        Assert.True(assets.IsDungeonMap(WideMap));
        Assert.True(assets.IsDungeonMap(0));
        Assert.Equal(2, assets.Dungeons.Count(row => row.MapId == WideMap));
        Assert.False(assets.IsDungeonMap(WideMap - 1));
        Assert.False(assets.IsDungeonMap(ulong.MaxValue));
    }

    [Fact]
    public void MapIndexDoesNotTruncateToUint()
    {
        Assert.False(Catalog().IsDungeonMap(unchecked((uint)WideMap)));
    }

    [Fact]
    public void BundledCatalogsKeepTheirRows()
    {
        var assets = fixture.Data.Dungeons;
        var dungeons = ReadTable<PRepeatableDungeonsTable>("P_RepeatableDungeonsTable");
        var types = ReadTable<PDungeonsTypeTable>("P_DungeonsTypeTable");
        var groups = ReadTable<PRepeatableDungeonsGroupTable>("P_RepeatableDungeonsGroupTable");

        Assert.NotEmpty(dungeons);
        Assert.Equal(dungeons.OrderBy(row => row.Id).Select(row => row.Id), assets.Dungeons.Select(row => row.Id));
        Assert.Equal(types.OrderBy(row => row.Id).Select(row => row.Id), assets.TypeInstances.Select(row => row.Id));
        Assert.Equal(groups.OrderBy(row => row.Id).Select(row => row.Id), assets.Groups.Select(row => row.Id));
        Assert.All(assets.Dungeons, row => Assert.Same(row, assets.Dungeon(row.Id)));
        Assert.All(assets.TypeInstances, row => Assert.Same(row, assets.TypeInstance(row.Id)));
        Assert.All(assets.Groups, row => Assert.Same(row, assets.Group(row.Id)));
    }

    [Fact]
    public void BundledMapIndexMatchesTheTable()
    {
        var dungeons = ReadTable<PRepeatableDungeonsTable>("P_RepeatableDungeonsTable");
        var maps = dungeons.Select(row => row.MapId).Append(0UL).Append(ulong.MaxValue).Distinct();

        foreach (var map in maps)
            Assert.Equal(dungeons.Any(row => row.MapId == map), fixture.Data.Dungeons.IsDungeonMap(map));
    }

    private T[] ReadTable<T>(string name) =>
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, T>>>(
            File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", name + ".json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })![name].Values.ToArray();
}
