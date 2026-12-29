using Lunaria.Game.Player;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>From Difficulty IV on, each Stay Bonus opening adds one of the two Epiphanies selected before the run.</summary>
[Collection("quest-gameplay")]
public sealed class WantedSelectedRewardTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint EliteStep = 5;
    private const uint EliteRoom = 1138;
    private const int Stamina = 1000;
    private const int Chests = 40;
    private static readonly uint[] Selected = [72500019, 72500013];

    private Player InClearedEliteRoom(bool select)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        if (select) Assert.Equal(0, player.Wanted.SelectDrops(Entry, [2, 0]).Result);

        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Step = EliteStep,
            Current = run.Current with {
                ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, EliteStep).Single().Id, EventId = EliteRoom, EventDone = true
            }
        });
        return player;
    }

    private static IEnumerable<uint> Epiphanies(Player player) => player.Equipment.All.Select(piece => piece.Tid);

    [Fact]
    public void ADoubleOpeningAddsTwoSelectedEpiphanies()
    {
        var player = InClearedEliteRoom(select: true);

        var (result, _, _, rounds) = player.WantedStaminaExchange(Entry, 2);

        Assert.Equal(0, result);
        Assert.Equal(2, Epiphanies(player).Count(Selected.Contains));
        Assert.Equal(2, rounds.Count);
        Assert.All(rounds, round => Assert.Single(round.Items, item => Selected.Contains(item.ItemId) && item.ItemCount == 1));
    }

    [Fact]
    public void BothSelectedEpiphaniesCanDrop()
    {
        var player = InClearedEliteRoom(select: true);
        var run = player.Wanted.CaptureRun()!;

        for (var chest = 0; chest < Chests; chest++)
        {
            player.Wanted.Load([], run);
            Assert.Equal(0, player.Progress.AddStamina(Stamina, DateTimeOffset.UtcNow));
            Assert.Equal(0, player.WantedStaminaExchange(Entry, 1).Result);
        }

        Assert.All(Selected, id => Assert.Contains(id, Epiphanies(player)));
        Assert.DoesNotContain(72500020u, Epiphanies(player));
    }

    [Fact]
    public void AChestWithoutASelectionIsRefusedForFree()
    {
        var player = InClearedEliteRoom(select: false);
        var stamina = player.Progress.Stamina;

        Assert.NotEqual(0, player.WantedStaminaExchange(Entry, 1).Result);

        Assert.Equal(stamina, player.Progress.Stamina);
        Assert.True(player.Wanted.CanRedeem);
    }
}
