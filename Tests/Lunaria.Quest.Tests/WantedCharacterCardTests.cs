using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The Privilege Cards written for one character are only drawn when it leads the team.</summary>
[Collection("quest-gameplay")]
public sealed class WantedCharacterCardTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint CardStep = 2;
    private const uint CardRoom = 12;
    private const int Draws = 300;
    private const uint Cinderella = 1501;
    private const uint Grimm = 1005;
    private const string QuestUnlockingWanted = "41002";

    private HashSet<uint> CharacterCardsOffered(params uint[] team)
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
            Gems = run.Gems! with { Characters = team },
            Current = run.Current with { ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, CardStep).Single().Id, EventId = CardRoom }
        };
        var offered = new HashSet<uint>();

        for (var draw = 0; draw < Draws; draw++)
        {
            player.Wanted.Load([], run);
            Assert.True(player.Wanted.OnBattleEnded(success: true).Completed);
            offered.UnionWith(player.Wanted.CaptureRun()!.Current.Awards.SelectMany(award => award.Options));
        }
        return offered.Where(id => fixture.Data.Wanted.Bless(id)!.TeamLimitType != WantedTeamLimit.None).ToHashSet();
    }

    [Fact]
    public void OnlyTheCardsOfTheMainCharacterAreOffered()
    {
        Assert.Equal([150101u, 150102u], CharacterCardsOffered(Cinderella, Grimm).Order());
        Assert.Equal([100501u, 100502u], CharacterCardsOffered(Grimm, Cinderella).Order());
    }

    [Theory]
    [InlineData(WantedTeamLimit.None, 9u, true)]
    [InlineData(WantedTeamLimit.AnyMember, 2u, true)]
    [InlineData(WantedTeamLimit.AnyMember, 9u, false)]
    [InlineData(WantedTeamLimit.MainCharacter, 1u, true)]
    [InlineData(WantedTeamLimit.MainCharacter, 2u, false)]
    public void ATeamLimitReadsTheMainCharacterFirst(WantedTeamLimit limit, uint allowed, bool expected) =>
        Assert.Equal(expected, limit.Allows([allowed], [1u, 2u]));
}
