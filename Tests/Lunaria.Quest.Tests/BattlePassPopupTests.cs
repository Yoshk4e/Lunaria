using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The pass screens show the claimed items from the reply, so no award notice may repeat them.</summary>
[Collection("quest-gameplay")]
public sealed class BattlePassPopupTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(1001u)]
    [InlineData(1002u)]
    public void ClaimedLevelsAreShownOnce(uint pass)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        Assert.True(player.BattlePasses.AddExp(pass, 1000).Changed);
        player.DrainGameplayChanges();

        var claim = player.ClaimBattlePassAwards(pass);

        Assert.Equal(0, claim.Code);
        Assert.NotEmpty(claim.Items);
        Assert.Empty(claim.Delivery.Presentation.OfType<SCAwardShowNtf>());
        Assert.Empty(player.DrainGameplayChanges().OfType<SCAwardShowNtf>());
    }
}
