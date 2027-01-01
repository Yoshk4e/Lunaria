using System.Globalization;
using System.Text.Json;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class AffinityProgressionLookupTests(QuestGameplayFixture fixture)
{
    private readonly PAffinityLevel[] _levels = JsonSerializer
        .Deserialize<Dictionary<string, Dictionary<string, PAffinityLevel>>>(
            File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_AffinityLevel.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!["P_AffinityLevel"].Values.ToArray();

    private AffinityAssets Assets => fixture.Data.Affinity;

    [Fact]
    public void TotalExpKeepsLevelBoundaries()
    {
        const uint currentExp = 17;
        foreach (var character in _levels.GroupBy(row => row.CharacterId))
        {
            var levels = character.Select(row => row.Level).Append(0u).Append(uint.MaxValue);
            foreach (var level in levels)
            {
                var expected = character.Where(row => row.Level < level).Aggregate(0UL, (sum, row) => sum + row.Exp);
                Assert.Equal(expected + currentExp, Assets.TotalExp(character.Key, level, currentExp));
            }
        }
    }

    [Fact]
    public void RewardsKeepRangeOrderAndDuplicates()
    {
        foreach (var character in _levels.GroupBy(row => row.CharacterId))
        {
            var levels = new[] { 0u, 1u, character.Max(row => row.Level) / 2, uint.MaxValue };
            foreach (var after in levels)
                foreach (var through in levels)
                {
                    var expected = character.Where(row => row.Level > after && row.Level <= through).OrderBy(row => row.Level)
                        .SelectMany(row => row.Reward).Select(ParseReward);
                    Assert.Equal(expected, Assets.Rewards(character.Key, after, through));
                }
        }
    }

    private static ItemGrant ParseReward(string value)
    {
        var parts = value.Split('=');
        return new(uint.Parse(parts[0], CultureInfo.InvariantCulture), uint.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    [Fact]
    public void LocationsUnlockAtTheirFirstLevel() => AssertUnlocks(row => row.UnlockLocationId, Assets.LocationUnlocked);

    [Fact]
    public void DatesUnlockAtTheirFirstLevel() => AssertUnlocks(row => row.UnlockAppointment, Assets.DateUnlocked);

    [Fact]
    public void AnimationsUnlockAtTheirFirstLevel() => AssertUnlocks(row => row.UnlockAnimation, Assets.AnimationUnlocked);

    private void AssertUnlocks(Func<PAffinityLevel, IEnumerable<uint>> select, Func<uint, uint, uint, bool> unlocked)
    {
        var ids = _levels.SelectMany(select).Distinct().ToArray();
        Assert.NotEmpty(ids);
        foreach (var character in _levels.GroupBy(row => row.CharacterId))
            foreach (var id in ids)
            {
                var first = character.Where(row => select(row).Contains(id)).OrderBy(row => row.Level).FirstOrDefault();
                if (first is null)
                    Assert.False(unlocked(character.Key, uint.MaxValue, id));
                else
                {
                    Assert.False(unlocked(character.Key, first.Level - 1, id));
                    Assert.True(unlocked(character.Key, first.Level, id));
                    Assert.True(unlocked(character.Key, uint.MaxValue, id));
                }
            }
    }

    [Theory]
    [InlineData(AffinityReadKind.Intel)]
    [InlineData(AffinityReadKind.Voice)]
    public void ReadableEntriesStayDistinctAndSorted(AffinityReadKind kind)
    {
        foreach (var character in _levels.GroupBy(row => row.CharacterId))
            foreach (var level in character.Select(row => row.Level).Append(0u).Append(uint.MaxValue))
            {
                var expected = character.Where(row => row.Level <= level)
                    .SelectMany(row => kind == AffinityReadKind.Intel ? row.UnlockIntel : row.UnlockVoices).Distinct().Order();
                Assert.Equal(expected, Assets.Readable(character.Key, level, kind));
            }
    }

    [Fact]
    public void UnknownCharactersHaveNoProgression()
    {
        Assert.Equal(17UL, Assets.TotalExp(uint.MaxValue, uint.MaxValue, 17));
        Assert.Empty(Assets.Rewards(uint.MaxValue, 0, uint.MaxValue));
        Assert.Empty(Assets.Readable(uint.MaxValue, uint.MaxValue, AffinityReadKind.Intel));
        Assert.Empty(Assets.Readable(uint.MaxValue, uint.MaxValue, AffinityReadKind.Voice));
        Assert.False(Assets.LocationUnlocked(uint.MaxValue, uint.MaxValue, _levels.SelectMany(row => row.UnlockLocationId).First()));
        Assert.False(Assets.DateUnlocked(uint.MaxValue, uint.MaxValue, _levels.SelectMany(row => row.UnlockAppointment).First()));
        Assert.False(Assets.AnimationUnlocked(uint.MaxValue, uint.MaxValue, _levels.SelectMany(row => row.UnlockAnimation).First()));
    }

    [Fact]
    public void MissingUnlocksRemainUnavailable()
    {
        foreach (var character in _levels.Select(row => row.CharacterId).Distinct())
        {
            Assert.False(Assets.LocationUnlocked(character, uint.MaxValue, uint.MaxValue));
            Assert.False(Assets.DateUnlocked(character, uint.MaxValue, uint.MaxValue));
            Assert.False(Assets.AnimationUnlocked(character, uint.MaxValue, uint.MaxValue));
            Assert.False(Assets.AnimationUnlocked(character, uint.MaxValue, 0));
        }
    }
}
