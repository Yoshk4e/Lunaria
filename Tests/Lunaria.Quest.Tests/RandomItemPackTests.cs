using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Packs that open on their own and draw their contents from S_DropTable.</summary>
[Collection("quest-gameplay")]
public sealed class RandomItemPackTests(QuestGameplayFixture fixture)
{
    // Lv. 20 Random Addenda: draws one of six packs, each holding reputation and further packs of random Addenda.
    private const uint RandomAddendaPack = 13000101;
    // One random Addendum.
    private const uint AddendumPack = 81201001;
    private const uint UndefinedPack = 81201007;

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        return player;
    }

    [Fact]
    public void ANestedRandomPackGivesItsAddenda()
    {
        var player = NewPlayer();
        var before = player.Equipment.All.Count();

        var delivery = player.GrantRewards([new(RandomAddendaPack, 1)], EnmItemReason.EnmItemChangeWantedExchange);

        Assert.Empty(delivery.Mailed);
        Assert.Empty(delivery.Undelivered);
        Assert.True(player.Equipment.All.Count() > before);
    }

    [Fact]
    public void EachPackOfAStackDrawsItsOwnContents()
    {
        var player = NewPlayer();
        var before = player.Equipment.All.Count();

        var delivery = player.GrantRewards([new(AddendumPack, 20)], EnmItemReason.EnmItemChangeWantedExchange);

        Assert.Equal(before + 20, player.Equipment.All.Count());
        Assert.True(delivery.Enrolled.Select(grant => grant.ItemId).Distinct().Count() > 1);
    }

    [Fact]
    public void APackNoTableDefinesIsStillMailed()
    {
        Assert.False(fixture.Data.Drops.Exists(UndefinedPack) || fixture.Data.DropTable.Exists(UndefinedPack));

        var delivery = NewPlayer().GrantRewards([new(UndefinedPack, 1)], EnmItemReason.EnmItemChangeWantedExchange);

        Assert.Equal(new ItemGrant(UndefinedPack, 1), Assert.Single(delivery.Mailed));
    }
}
