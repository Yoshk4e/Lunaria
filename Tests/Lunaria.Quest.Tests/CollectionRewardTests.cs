using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CollectionRewardTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(205u)]
    [InlineData(206u)]
    [InlineData(20601u)]
    public void ServerDropsSupplyCollectionRewards(uint template)
    {
        var rewards = fixture.Data.Collections.Rewards(template, new Random(1));

        Assert.Contains(new ItemGrant(1, 500), rewards);
        Assert.Contains(new ItemGrant(14020001, 5), rewards);
        Assert.Contains(new ItemGrant(14030001, 1), rewards);
    }

    [Fact]
    public void ChestKeepsFixedGroupRewards()
    {
        var rewards = fixture.Data.Collections.Rewards(200, new Random(1));

        Assert.Contains(new ItemGrant(770002, 5), rewards);
        Assert.Contains(new ItemGrant(11201001, 2), rewards);
        Assert.Contains(new ItemGrant(12220001, 2), rewards);
        Assert.Contains(new ItemGrant(1, 1000), rewards);
        Assert.Contains(new ItemGrant(770004, 10), rewards);
    }

    [Fact]
    public void NearbyChestGrantsItemsOnce()
    {
        const ulong chestId = 100021;
        var placed = fixture.Data.Collections.WorldObject(chestId)!;
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.Map.Load(placed.BlockId, 0, [], [],
            ((int)placed.PosX, (int)placed.PosY, (int)placed.PosZ));
        var before = player.OwnedItemCount(11201001);
        var now = DateTimeOffset.UtcNow;

        var result = player.Collect(chestId, ENU_COLLECTION_OP.EnCollectionOpCollect, now);

        Assert.Equal(0, result.Code);
        Assert.Equal(before + 2, player.OwnedItemCount(11201001));
        Assert.NotEmpty(result.Outcome!.Delivery.Presentation);
        Assert.Contains(player.DrainGameplayChanges(), change => change is SCItemBagChangeNtf);
        Assert.NotEqual(0, player.Collect(chestId, ENU_COLLECTION_OP.EnCollectionOpCollect, now).Code);
        Assert.Equal(before + 2, player.OwnedItemCount(11201001));
    }

    [Fact]
    public void UnknownDropIsUnresolved()
    {
        Assert.False(fixture.Data.Collections.CanResolveRewards(101));
    }
}
