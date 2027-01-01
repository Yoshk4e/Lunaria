using System.Globalization;
using System.Text.Json;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class ConstellationLookupTests(QuestGameplayFixture fixture)
{
    private const uint Character = 1004;
    private const uint OtherCharacter = 1005;
    private const uint AwakenItem = 21900104;

    private static readonly PConstellationTable FirstPoint = new() {
        Id = 10, CharacterId = Character, Point = 1, AttributeType = ["ATK_Add", "MAXHP"], AttributeValue = [7, 11]
    };
    private static readonly PConstellationTable ThirdPoint = new() {
        Id = 30, CharacterId = Character, Point = 3, AttributeType = ["ATK_Add", "DEF_Multi"], AttributeValue = [2, 3]
    };

    private static readonly PConstellationTable[] Points = [
        ThirdPoint,
        new() { Id = 40, CharacterId = OtherCharacter, Point = 1, AttributeType = ["HP"], AttributeValue = [5] },
        FirstPoint,
        new() { Id = 20, CharacterId = Character, Point = 2, AttributeType = ["DEF", "ATK_Add"], AttributeValue = [13, 17] }
    ];

    private ConstellationAssets Catalog(IEnumerable<PConstellationTable> points) => new(
        points.ToDictionary(row => row.Id.ToString(CultureInfo.InvariantCulture)),
        new Dictionary<string, PCharacterTable> { ["character"] = new() { Id = Character, AwakenItemId = AwakenItem } },
        fixture.Data.Inside);

    [Fact]
    public void ModifiersKeepRowAndAttributeOrder()
    {
        var inside = fixture.Data.Inside;

        Assert.Equal([
            inside.Modifier("ATK_Add", 2), inside.Modifier("DEF_Multi", 3),
            inside.Modifier("ATK_Add", 7), inside.Modifier("MAXHP", 11),
            inside.Modifier("DEF", 13), inside.Modifier("ATK_Add", 17)
        ], Catalog(Points).Modifiers(Character, 3));
    }

    [Fact]
    public void ModifiersOnlyIncludeReachedPoints()
    {
        var assets = Catalog(Points);
        var inside = fixture.Data.Inside;

        Assert.Empty(assets.Modifiers(Character, 0));
        Assert.Equal([inside.Modifier("ATK_Add", 7), inside.Modifier("MAXHP", 11)], assets.Modifiers(Character, 1));
        Assert.Equal([
            inside.Modifier("ATK_Add", 7), inside.Modifier("MAXHP", 11),
            inside.Modifier("DEF", 13), inside.Modifier("ATK_Add", 17)
        ], assets.Modifiers(Character, 2));
    }

    [Fact]
    public void MaximaAndPointLookupsStayCharacterScoped()
    {
        var assets = Catalog(Points);

        Assert.Equal(3u, assets.MaxLevel(Character));
        Assert.Equal(1u, assets.MaxLevel(OtherCharacter));
        Assert.True(assets.Exists(Character, 3));
        Assert.False(assets.Exists(OtherCharacter, 3));
        Assert.Equal(AwakenItem, assets.CostItem(Character));
        Assert.Equal([fixture.Data.Inside.Modifier("HP", 5)], assets.Modifiers(OtherCharacter, uint.MaxValue));
    }

    [Fact]
    public void UnknownCharactersHaveNoPoints()
    {
        var assets = Catalog(Points);

        Assert.Equal(0u, assets.MaxLevel(uint.MaxValue));
        Assert.False(assets.Exists(uint.MaxValue, 1));
        Assert.Empty(assets.Modifiers(uint.MaxValue, uint.MaxValue));
        Assert.Throws<KeyNotFoundException>(() => assets.CostItem(uint.MaxValue));
    }

    [Fact]
    public void EmptyCatalogHasNoProgression()
    {
        var assets = Catalog([]);

        Assert.Equal(0u, assets.MaxLevel(Character));
        Assert.Empty(assets.Modifiers(Character, uint.MaxValue));
    }

    [Fact]
    public void SparsePointsKeepTheirActualMaximum()
    {
        var assets = Catalog([ThirdPoint, FirstPoint]);

        Assert.Equal(3u, assets.MaxLevel(Character));
        Assert.False(assets.Exists(Character, 2));
        Assert.Equal(assets.Modifiers(Character, 1), assets.Modifiers(Character, 2));
    }

    [Fact]
    public void DuplicateCharacterPointsStillFailLoading()
    {
        Assert.Throws<ArgumentException>(() => Catalog([ThirdPoint, ThirdPoint with { Id = 31 }]));
    }

    [Fact]
    public void InvalidAttributesFailOnlyWhenReached()
    {
        var invalid = ThirdPoint with { AttributeValue = [2] };
        var assets = Catalog([invalid, FirstPoint]);

        Assert.Equal(2, assets.Modifiers(Character, 1).Count());
        var modifiers = assets.Modifiers(Character, 3);
        var error = Assert.Throws<ResourceException>(() => modifiers.ToArray());

        Assert.Equal("P_ConstellationTable.json", error.Path);
    }

    [Fact]
    public void BundledPointsKeepTheirModifierSequence()
    {
        var tables = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, PConstellationTable>>>(
            File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_ConstellationTable.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        foreach (var character in tables["P_ConstellationTable"].Values.GroupBy(row => row.CharacterId))
        {
            Assert.Equal(character.Max(row => row.Point), fixture.Data.Constellations.MaxLevel(character.Key));
            foreach (var level in character.Select(row => row.Point).Append(0u).Append(uint.MaxValue))
            {
                var expected = character.Where(row => row.Point <= level).SelectMany(row => row.AttributeType
                    .Select((name, index) => fixture.Data.Inside.Modifier(name, row.AttributeValue[index])));
                Assert.Equal(expected, fixture.Data.Constellations.Modifiers(character.Key, level));
            }
        }
    }
}
