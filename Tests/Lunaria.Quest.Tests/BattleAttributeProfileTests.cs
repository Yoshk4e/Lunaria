using Google.Protobuf;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BattleAttributeProfileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lunaria-battle-profile-" + Guid.NewGuid());
    private readonly QuestGameplayFixture _fixture;

    public BattleAttributeProfileTests(QuestGameplayFixture fixture)
    {
        _fixture = fixture;
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void BundledProfileProvidesCombatStats()
    {
        var assets = _fixture.Data.BattleData;
        Assert.True(assets.HasDefaultProfile);
        var fields = ReadFields(assets.Get(77)!);
        Assert.True(fields[4] > 0);
        Assert.True(fields[5] > 0);
        Assert.True(fields[9] > 0);
        Assert.Equal(1L, fields[41]);
    }

    [Fact]
    public void FourRequestedRowsAreIssued()
    {
        WriteProfile("""{"maxHp":2000,"attack":60,"attributeGrowthId":101}""");
        var assets = new BattleDataAssets(_directory);
        var manager = new BattleDataManager(assets, () => 3, 1);
        uint[] ids = [1, 17, 42011, uint.MaxValue];
        var response = manager.Get(new() {
            BattleKey = 1,
            PlayData = new() { Type = (uint)EBattleType.EnmBattleTypeBoss, Id = 1000001, AttrIds = { ids } }
        });

        Assert.Equal(0, response.Result);
        Assert.Equal(ids, response.Data.Select(row => row.AttrId));
        Assert.All(response.Data, row => {
            Assert.Equal(0, row.Result);
            Assert.NotEmpty(row.Data);
            Assert.Equal((long)row.AttrId, ReadFields(assets.Get(row.AttrId)!)[2]);
        });
        Assert.Equal(ids, Assert.Single(manager.Save.Issued).Attributes.OrderBy(id => id));
    }

    [Fact]
    public void UsesRecoveredNativeFieldNumbers()
    {
        WriteProfile("""{"maxHp":2000,"elementDamageResistance":123,"counterattackMultiplier":1,"pursuitDamageReduction":-12,"staggerTriggerCount":2}""");
        var fields = ReadFields(new BattleDataAssets(_directory).Get(77)!);

        Assert.Equal(7, fields.Count);
        Assert.Equal(77001L, fields[1]);
        Assert.Equal(77L, fields[2]);
        Assert.Equal(2000L, fields[4]);
        Assert.Equal(123L, fields[7]);
        Assert.Equal(1L, fields[35]);
        Assert.Equal(-12L, fields[40]);
        Assert.Equal(2L, fields[41]);
    }

    [Theory]
    [InlineData(42011u, 42011001L)]
    [InlineData(42012u, 42012001L)]
    [InlineData(17u, 17001L)]
    [InlineData(15u, 15001L)]
    [InlineData(uint.MaxValue, 4294967295001L)]
    public void SerializedRowIncludesTableId(uint attributeId, long expectedId)
    {
        WriteProfile("""{"maxHp":2000}""");
        var fields = ReadFields(new BattleDataAssets(_directory).Get(attributeId)!);

        Assert.True(fields.TryGetValue(1, out var rowId));
        Assert.Equal(expectedId, rowId);
        Assert.Equal((long)attributeId, fields[2]);
    }

    [Fact]
    public void InstalledRowTakesPriority()
    {
        WriteProfile("""{"maxHp":2000}""");
        byte[] original = [0x10, 0x4d, 0x20, 0x64];
        File.WriteAllBytes(Path.Combine(_directory, "77.bin"), original);
        var assets = new BattleDataAssets(_directory);

        Assert.Equal(original, assets.Get(77)!.ToByteArray());
        Assert.Equal(2000L, ReadFields(assets.Get(78)!)[4]);
        Assert.Null(assets.Get(0));
    }

    [Theory]
    [InlineData("{\"maxHp\":0}")]
    [InlineData("{\"maxHp\":2000,\"attack\":-1}")]
    [InlineData("{\"maxHp\":2000,\"unknown\":1}")]
    [InlineData("{\"maxHp\":2000,\"19\":1}")]
    [InlineData("null")]
    public void InvalidProfileFailsAtLoad(string json)
    {
        WriteProfile(json);
        Assert.Throws<ResourceException>(() => new BattleDataAssets(_directory));
    }

    private void WriteProfile(string json) => File.WriteAllText(Path.Combine(_directory, "default.json"), json);

    private static Dictionary<int, long> ReadFields(ByteString payload)
    {
        using var input = payload.CreateCodedInput();
        Dictionary<int, long> values = [];
        while (!input.IsAtEnd)
        {
            var tag = input.ReadTag();
            Assert.Equal(WireFormat.WireType.Varint, WireFormat.GetTagWireType(tag));
            values.Add(WireFormat.GetTagFieldNumber(tag), input.ReadInt64());
        }
        return values;
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
