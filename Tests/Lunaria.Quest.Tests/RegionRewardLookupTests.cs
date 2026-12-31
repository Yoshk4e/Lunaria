using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RegionRewardLookupTests(QuestGameplayFixture fixture)
{
    private const ulong SubRegion = 100;
    private const uint Material = 11201003;

    private static Dictionary<string, T> Empty<T>() => new();

    private RegionProgressAssets Catalog(bool missingReward = false) => new(
        progress: Empty<PRegionProgressTable>(),
        rewards: new Dictionary<string, PRegionRewardTable> {
            ["region"] = new() { Id = SubRegion, Reward = missingReward ? [999] : [3, 1, 2, 1] }
        },
        rewardData: new Dictionary<string, PRegionRewardDataTable> {
            ["first"] = new() { Id = 1, PrograssValue = 50, RewardId = [Material], RewardNum = [1] },
            ["tied"] = new() { Id = 2, PrograssValue = 50, RewardId = [Material], RewardNum = [2] },
            ["last"] = new() { Id = 3, PrograssValue = 100, RewardId = [Material], RewardNum = [3] }
        },
        sequences: Empty<PRegionSequenceTable>(),
        subRegions: Empty<PSubRegionTable>(),
        regions: new Dictionary<string, PRegionTable> { ["region"] = new() { Id = 1 } },
        regist: new Dictionary<string, PRegionProgressTypeRegistTable> { ["type"] = new() { SequenceType = 1 } },
        readTargets: Empty<CSubRegionConfigReadTarget>(),
        morgueProgress: Empty<PRegionProgressTableMorgue>(),
        fourProgress: Empty<PRegionProgressTableFour>(),
        dayfairProgress: Empty<PRegionProgressTableDayfair>(),
        morgueSequences: Empty<PRegionSequenceTableMorgue>(),
        fourSequences: Empty<PRegionSequenceTableFour>(),
        dayfairSequences: Empty<PRegionSequenceTableDayfair>(),
        collectionBlocks: Empty<PCollectionSubRegionMapping>(),
        items: fixture.Data.Items,
        securityLevels: [new PRegionalSecurityLevel { Id = 1, SafetyVal = 0 }]);

    [Fact]
    public void ThresholdSortingKeepsTiesAndRepeatedRewards()
    {
        Assert.Equal([1u, 2u, 1u, 3u], Catalog().Rewards(SubRegion).Select(row => row.Id));
    }

    [Fact]
    public void MissingReferencesStillFailDuringLoading()
    {
        var error = Assert.Throws<ResourceException>(() => Catalog(missingReward: true));

        Assert.Equal("P_RegionRewardDataTable.json", error.Path);
        Assert.Contains("999", error.Message);
    }

    [Fact]
    public void UnknownSubregionsHaveNoRewardList()
    {
        Assert.Empty(Catalog().Rewards(ulong.MaxValue));
    }

    [Fact]
    public void CachedRewardListsAreReadOnly()
    {
        var assets = Catalog();
        var rewards = assets.Rewards(SubRegion);

        Assert.Same(rewards, assets.Rewards(SubRegion));
        Assert.Throws<NotSupportedException>(() => ((IList<PRegionRewardDataTable>)rewards).Clear());
    }

    [Fact]
    public void RegionCatalogsKeepTheirSortedOrder()
    {
        var assets = fixture.Data.RegionProgress;

        Assert.Equal(assets.Regions.Order(), assets.Regions);
        Assert.Equal(assets.TrackedSubRegions.Order(), assets.TrackedSubRegions);
        Assert.Same(assets.Regions, assets.Regions);
        Assert.Same(assets.TrackedSubRegions, assets.TrackedSubRegions);
    }

    [Fact]
    public void ClaimEligibilityRemainsLive()
    {
        var assets = fixture.Data.RegionProgress;
        var subRegion = assets.TrackedSubRegions.First(id => assets.Rewards(id).Count > 0 && assets.Sequences(id).Count > 0
            && assets.Sequences(id).All(sequence => assets.SequenceRow(id, sequence)!.ParamNum > 0));
        var manager = new RegionProgressManager(fixture.Data);
        var complete = assets.Sequences(subRegion).Select(id => (id, assets.SequenceRow(subRegion, id)!.ParamNum));
        manager.Load([(subRegion, complete, Array.Empty<uint>().AsEnumerable())]);
        var rewards = assets.Rewards(subRegion);

        Assert.True(manager.CanClaim(subRegion));
        var eligible = manager.EligibleRewards(subRegion);
        Assert.NotEmpty(eligible);
        manager.MarkClaimed(subRegion, eligible.Select(row => row.PrograssValue).ToArray());

        Assert.False(manager.CanClaim(subRegion));
        Assert.Empty(manager.EligibleRewards(subRegion));
        Assert.Same(rewards, assets.Rewards(subRegion));
    }
}
