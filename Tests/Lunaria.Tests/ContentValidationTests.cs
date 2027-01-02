using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class ContentValidationTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void BundledContent_ReportsKnownGapsAndOverrides_WithoutRejectingValidCreatureCounts()
    {
        var warnings = ContentValidator.Validate(fixture.Root);
        Assert.Contains(warnings, w => w.Table == "P_CollectionTable" && w.Message.Contains("410002"));
        Assert.Contains(warnings, w => w.Table == "P_SkillGrowthCostTable" && w.Message.Contains("reference 3."));
        Assert.Contains(warnings, w => w.Table == "gameplay-policy" && w.Message.Contains("11720001"));
        Assert.DoesNotContain(warnings, w => w.Table == "P_RegionSequenceTable_Dayfair" && w.Row == "1142079601");
        Assert.DoesNotContain(warnings, w => w.Feature == "validation coverage");
        // Include unreachable teleports and objectives that lack enough placed objects.
        Assert.Equal(["1", "1111012401", "1112012401", "1114012401", "1122012401", "1123012401", "1125069901",
            "1125069902", "1126012401", "1141012401", "1142012401", "1142089701", "1142089702", "1142089703",
            "1142089704", "1142089705"],
            warnings.Where(w => w.Feature == "exploration" && w.Field == "paramNum").Select(w => w.Row).Order());
        Assert.DoesNotContain(warnings, w => w.Usage == "coverage gap");
        Assert.Equal(["11420330", "11420331", "11420332", "11420333"],
            warnings.Where(w => w.Message.Contains("C_BattleFieldSystemTable")).Select(w => w.Row).Order());
    }

    [Fact]
    public void UnknownBattlefields_AreReported()
    {
        using var copy = new Support.AssetCopy(fixture.Root);
        copy.EditTable("C_RepeatableDungeonsBattleTable", rows => rows["203002001"]!["battleFieldId"] = uint.MaxValue);
        var warnings = ContentValidator.Validate(copy.Root);

        Assert.Contains(warnings, w => w.Table == "C_RepeatableDungeonsBattleTable" && w.Row == "203002001"
            && w.Message == "Missing C_BattleFieldSystemTable reference 4294967295.");
    }

    [Fact]
    public async Task MissingTargetsAndImpossibleObjectives_AreActionableAdvisories()
    {
        using var copy = new Support.AssetCopy(fixture.Root);
        copy.EditTable("P_RegionSequenceTable_Dayfair", rows => rows["1142042101"]!["paramNum"] = 2);
        var warnings = ContentValidator.Validate(copy.Root);
        Assert.Contains(warnings, w => w.Row == "1142042101" && w.Field == "paramNum"
            && w.Usage == "referenced by content" && w.Message.Contains("at most 1"));
        var logger = new WarningLogger();
        await new GameData(copy.Root, logger).StartAsync(default);
        Assert.True(logger.Count > 0); // Advisory failures must not block resource startup.
    }

    private sealed class WarningLogger : ILogger<GameData>
    {
        public int Count { get; private set; }
        public bool IsEnabled(LogLevel level) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { if (level == LogLevel.Warning) Count++; }
    }
}
