using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Some Privilege Cards ship as rows only: the client shows an error text in place of the card.</summary>
[Collection("quest-gameplay")]
public sealed class WantedUnreleasedCardTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint CardStep = 2;
    private const uint CardRoom = 12;
    private const int Draws = 1500;
    private const uint Cinderella = 1501;
    private const string QuestUnlockingWanted = "41002";

    [Fact]
    public void UnreleasedCardsAreNeverOffered()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        run = run with {
            Step = CardStep,
            Gems = run.Gems! with { Characters = [Cinderella] },
            Current = run.Current with { ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, CardStep).Single().Id, EventId = CardRoom }
        };
        var offered = new HashSet<uint>();

        for (var draw = 0; draw < Draws; draw++)
        {
            player.Wanted.Load([], run);
            Assert.True(player.Wanted.OnBattleEnded(success: true).Completed);
            offered.UnionWith(player.Wanted.CaptureRun()!.Current.Awards.SelectMany(award => award.Options));
        }

        Assert.NotEmpty(offered);
        Assert.DoesNotContain(offered, fixture.Data.Policy.Wanted.UnreleasedBlesses.Contains);
    }

    [Fact]
    public void EveryReleasedCardHasItsEffects() =>
        Assert.All(fixture.Data.Wanted.AllBlesses.Where(bless => !fixture.Data.Policy.Wanted.UnreleasedBlesses.Contains(bless.Id)),
            bless => Assert.All(bless.Effect, id => fixture.Data.Wanted.Effect(id)));

    [Fact]
    public void EveryUnreleasedCardExists() =>
        Assert.All(fixture.Data.Policy.Wanted.UnreleasedBlesses, id => Assert.NotNull(fixture.Data.Wanted.Bless(id)));
}
