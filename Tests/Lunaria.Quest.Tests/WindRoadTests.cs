using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WindRoadTests(QuestGameplayFixture fixture)
{
    private const ulong Region = 100001001002;
    private const ulong OpenRoad = 11122701;

    private Player EnterRegion()
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "wind-road", "wind-road", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Map.Load(Region, 0, [], [], (0, 0, 0));
        return player;
    }

    [Fact]
    public void OpenRoadsAreListedBeforeTheirRegionIsDiscovered()
    {
        var player = EnterRegion();
        player.Map.Load(211001001001, 0, [], [], (0, 0, 0));

        var listed = player.UnlockedWindRoads().WindRoads.SelectMany(group => group.WindRoadId).ToHashSet();

        Assert.Contains(OpenRoad, listed);
        Assert.False(player.WindRoads.Has(OpenRoad));
        Assert.DoesNotContain(fixture.Data.WindRoads.Roads, road => listed.Contains(road.Id) && (road.CostId != 0 || road.TaskCompletion != 0));
    }

    [Fact]
    public void EnteringARegionUnlocksItsOpenRoadsWithoutBanners()
    {
        var player = EnterRegion();
        player.DrainGameplayChanges();

        player.RefreshGlobalUnlocks();

        Assert.True(player.WindRoads.Has(OpenRoad));
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCUnlockWindRoadNtf);
    }

    [Fact]
    public void BoughtRoadIsStillAnnounced()
    {
        var player = EnterRegion();
        var road = fixture.Data.WindRoads.Roads.First(row => row.SubRegionId == Region && row.CostId != 0);
        player.Wallet.Credit((int)road.CostId, road.CostCount);
        player.DrainGameplayChanges();

        Assert.Equal(0, player.UnlockWindRoadByCost(road.Id).Result);

        var notice = Assert.Single(player.DrainGameplayChanges().OfType<SCUnlockWindRoadNtf>());
        Assert.Equal([road.Id], notice.WindRoadData.WindRoadId);
    }
}
