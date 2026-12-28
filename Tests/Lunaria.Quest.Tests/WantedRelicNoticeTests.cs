using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client shows the gains of a run in the order the server announces them.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRelicNoticeTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint ShopStep = 4;
    private const uint ShopRoom = 1301;
    private const uint Shop = 111;
    private const uint SecretShakerGood = 3011;
    private const uint SecretShaker = 2015;

    [Fact]
    public void AMementoIsAnnouncedBeforeTheCardItGrants()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();

        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        var run = player.Wanted.CaptureRun()!;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, ShopStep).Single();
        player.Wanted.Load([], run with {
            Step = ShopStep,
            CoinsTotal = 1000,
            CoinsCurrent = 1000,
            Current = run.Current with { ProcessId = process.Id, EventId = ShopRoom },
            Shops = [new(Shop, [SecretShakerGood], new Dictionary<uint, uint>())]
        });
        player.DrainGameplayChanges();

        Assert.Equal(0, player.BuyWantedShopGood(Shop, SecretShakerGood, 1).Result);

        var changes = player.DrainGameplayChanges().ToList();
        var memento = changes.FindIndex(change => change is SCWantedRelicsNtf notice && notice.RelicsIds.Contains(SecretShaker));
        var card = changes.FindIndex(change => change is SCWantedBlessNtf { BlessIds.Count: > 0 });
        Assert.True(memento >= 0 && card > memento, $"memento at {memento}, card at {card}");
    }
}
