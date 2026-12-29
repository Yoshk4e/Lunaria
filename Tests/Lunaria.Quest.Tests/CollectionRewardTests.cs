using Lunaria.Game.Characters;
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

        Assert.Contains(new ItemGrant(1, 120), rewards);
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

    [Theory]
    [InlineData(100121001ul, 1000u, 6000u)]
    [InlineData(100128001ul, 7500u, (uint)TeamLiquid.MaxBasisPoints)]
    public void EnergyPickupRestoresMatchingElementOnce(ulong id, uint initial, uint expected)
    {
        const uint fireCharacter = 1501;
        const uint gravityCharacter = 1001;
        var placed = fixture.Data.Collections.WorldObject(id)!;
        var player = new Player(1, fixture.Data);
        var fire = player.Characters.Add(player.Guid, fireCharacter).InstId;
        var gravity = player.Characters.Add(player.Guid, gravityCharacter).InstId;
        Assert.Equal(0, player.Teams.SetMembers(TeamManager.BigWorldTeamId,
            [(1, fire, fireCharacter), (2, gravity, gravityCharacter)], player.Characters));
        Assert.True(player.Teams.ApplyCharacterLiquid([new CharacterTemporaryLiquid { CharaUid = fire, Value = initial }]));
        player.Map.Load(placed.BlockId, 0, [], [], ((int)placed.PosX, (int)placed.PosY, (int)placed.PosZ));
        var now = DateTimeOffset.UtcNow;

        Assert.Equal(0, player.Collect(id, ENU_COLLECTION_OP.EnCollectionOpCollect, now).Code);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCTemporaryLiquidPoolNtf>());
        Assert.Equal(expected, Assert.Single(update.CharacterTemporaryLiquid, entry => entry.CharaUid == fire).Value);
        Assert.Equal(0u, Assert.Single(update.CharacterTemporaryLiquid, entry => entry.CharaUid == gravity).Value);

        Assert.NotEqual(0, player.Collect(id, ENU_COLLECTION_OP.EnCollectionOpCollect, now).Code);
        Assert.Empty(player.DrainGameplayChanges().OfType<SCTemporaryLiquidPoolNtf>());
    }
}
