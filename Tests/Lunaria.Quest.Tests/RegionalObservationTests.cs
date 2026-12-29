using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RegionalObservationTests(QuestGameplayFixture fixture)
{
    private const ulong Subregion = 100001001001;
    private const uint Sequence = 1111001001;
    private const uint Observation = 1010007;
    private const uint Marked = 1010017;
    private const uint OtherSubregionObservation = 1001004;

    [Fact]
    public void ObservationUpdatesDistrictOnce()
    {
        var player = new Player(1, fixture.Data);

        Assert.Equal(EnmObserveCollectibleState.EnmOcsFullyObserved, player.ObserveMemory(Observation).ObserveState);
        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCSubRegionUpdateNtf>());
        Assert.Equal(Subregion, update.SubRegionData.SubRegionId);
        Assert.Equal(1u, SequenceCount(update.SubRegionData));
        Assert.Equal((int)EnmTextCode.EnmTextUrbanMemoryAlreadyObserved, player.ObserveMemory(Observation).Result);
        Assert.Empty(player.DrainGameplayChanges().OfType<SCSubRegionUpdateNtf>());
    }

    [Fact]
    public void LoginCountsSavedObservationsInTheirDistrict()
    {
        var player = new Player(1, fixture.Data);
        var complete = EnmObserveCollectibleState.EnmOcsFullyObserved;
        player.Memories.Load(new MemorySave {
            Observations = [
                new(Observation, complete),
                new(Marked, EnmObserveCollectibleState.EnmOcsMarked),
                new(OtherSubregionObservation, complete)
            ]
        });

        player.CompleteRoleLogin();

        Assert.Equal(1u, SequenceCount(District(player)));
        player.RecalculateRegionProgress();
        Assert.Equal(1u, SequenceCount(District(player)));
    }

    private static SubRegionProgress District(Player player) =>
        player.RegionProgress.ToRegionProgress().RegionProgress.SelectMany(region => region.SubRegionProgress)
            .Single(region => region.SubRegionId == Subregion);

    private static uint SequenceCount(SubRegionProgress region) =>
        Assert.Single(region.Progress, item => item.SequenceId == Sequence).Count;
}
