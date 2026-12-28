using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedSettlementTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;

    private Player InRun()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        return player;
    }

    [Fact]
    public void EndingTheRunClearsItFromTheCaseSimulationScreen()
    {
        var player = InRun();
        var poster = fixture.Data.Wanted.Entry(Entry)!.WantedPosterId;
        Assert.Equal(Entry, player.Wanted.OutsideUpdate(Entry)!.Data.CurrentId);
        player.DrainGameplayChanges();

        Assert.Equal(0, player.WantedOver().Result);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCWantedOutsideDataNtf>());
        Assert.Equal(poster, update.Data.TypeId);
        Assert.Equal(0u, update.Data.CurrentId);
        Assert.Equal(0u, update.Data.CurrentStep);
        Assert.Contains(update.Data.WantedList, entry => entry.Id == Entry);
        Assert.Equal(player.Wanted.ToOutsideData(0).WantedTypes.Single(type => type.TypeId == poster), update.Data);
    }

    [Fact]
    public void ARefusedEndSendsNoUpdate()
    {
        var player = new Player(1, fixture.Data);

        Assert.NotEqual(0, player.WantedOver().Result);

        Assert.Empty(player.DrainGameplayChanges().OfType<SCWantedOutsideDataNtf>());
    }
}
