using System.Text.Json;
using Google.Protobuf;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MonsterBattleProfileTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void CatalogAttributeRowsAreAvailable()
    {
        using var catalog = ReadCatalog();
        var profiles = catalog.RootElement.GetProperty("profiles");
        Assert.Equal(116, profiles.EnumerateObject().Count());
        foreach (var profile in profiles.EnumerateObject())
        {
            var id = uint.Parse(profile.Name);
            var fields = Fields(fixture.Data.BattleData, id);
            Assert.Equal((long)id * 1000 + 1, fields[1]);
            Assert.Equal((long)id, fields[2]);
            Assert.True(fields[4] > 0);
        }
        foreach (var link in catalog.RootElement.GetProperty("instances").EnumerateObject())
        {
            var id = link.Value.GetProperty("attributeId");
            if (id.ValueKind != JsonValueKind.Null)
                Assert.NotNull(fixture.Data.BattleData.Get(id.GetUInt32()));
        }
    }

    [Fact]
    public void PrologueWeaponsHaveDifferentStats()
    {
        var knife = Fields(fixture.Data.BattleData, 42011);
        var gun = Fields(fixture.Data.BattleData, 42012);
        var boss = Fields(fixture.Data.BattleData, 70101);
        Assert.True(knife[4] > gun[4]);
        Assert.True(knife[5] < gun[5]);
        Assert.True(boss[4] > knife[4]);
        Assert.True(boss[9] > knife[9]);
    }

    [Fact]
    public void ShieldIsTougherThanRifleUser()
    {
        var shield = Fields(fixture.Data.BattleData, 35002);
        var rifle = Fields(fixture.Data.BattleData, 35003);
        Assert.True(shield[4] > rifle[4]);
        Assert.True(shield[6] > rifle[6]);
        Assert.True(shield[9] > rifle[9]);
    }

    [Fact]
    public void VariantLinksUseNativeAttributeIds()
    {
        using var catalog = ReadCatalog();
        var templates = catalog.RootElement.GetProperty("templates");
        Assert.Equal(43001u, templates.GetProperty("43007").GetProperty("attributeId").GetUInt32());
        Assert.Equal(35002u, templates.GetProperty("35005").GetProperty("attributeId").GetUInt32());
        var instances = catalog.RootElement.GetProperty("instances");
        Assert.Equal(15u, instances.GetProperty("7010101").GetProperty("attributeId").GetUInt32());
        Assert.Equal(16u, instances.GetProperty("4201102").GetProperty("attributeId").GetUInt32());
        Assert.NotEqual(Fields(fixture.Data.BattleData, 70101)[4], Fields(fixture.Data.BattleData, 15)[4]);
    }

    [Fact]
    public void BinaryRowsOverrideJsonProfiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lunaria-profile-precedence-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "profiles.json"), """{"77":{"maxHp":900},"78":{"maxHp":6000}}""");
            File.WriteAllText(Path.Combine(directory, "default.json"), """{"maxHp":2000}""");
            var explicitRow = fixture.Data.BattleData.Get(77)!;
            File.WriteAllBytes(Path.Combine(directory, "77.bin"), explicitRow.ToByteArray());
            var assets = new BattleDataAssets(directory);
            Assert.Equal(explicitRow, assets.Get(77));
            Assert.Equal(6000L, Fields(assets, 78)[4]);
            Assert.Equal(2000L, Fields(assets, 79)[4]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("{\"0\":{\"maxHp\":100}}")]
    [InlineData("{\"77\":{\"maxHp\":0}}")]
    [InlineData("{\"77\":{\"maxHp\":100,\"unknown\":1}}")]
    public void InvalidCatalogRowsFailAtLoad(string json)
    {
        var directory = Path.Combine(Path.GetTempPath(), "lunaria-invalid-profile-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "profiles.json"), json);
            Assert.Throws<ResourceException>(() => new BattleDataAssets(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private JsonDocument ReadCatalog() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.AssetsPath, "battle-data", "catalog.json")));

    private static Dictionary<int, long> Fields(BattleDataAssets assets, uint id)
    {
        using var input = assets.Get(id)!.CreateCodedInput();
        Dictionary<int, long> fields = [];
        while (!input.IsAtEnd)
        {
            var tag = input.ReadTag();
            fields.Add(WireFormat.GetTagFieldNumber(tag), input.ReadInt64());
        }
        return fields;
    }
}
