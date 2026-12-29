using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>
/// The client builds a team as soon as it is announced. When it also travels on the reply, the characters left over from
/// the previous map keep empty attacks and the whole team deals 0 damage.
/// </summary>
[Collection("quest-gameplay")]
public sealed class TeamTravelTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const string QuestUnlockingWanted = "41002";
    private const ulong Dungeon = 200008;

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        player.DrainGameplayChanges();
        return player;
    }

    private static void AssertSwitchedSilently(Player player, EnmTmpTeamType type)
    {
        Assert.Equal((int)type, player.CurrentTeamData()!.TeamType);
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCCharacterCurTeamRsp);
    }

    [Fact]
    public void ARunSwitchesTheTeamWithoutAnnouncingItBeforeEachTravel()
    {
        var player = NewPlayer();

        Assert.Equal(0, player.EnterWanted(Entry));
        AssertSwitchedSilently(player, EnmTmpTeamType.Wanted);

        Assert.Equal(0, player.LeaveWanted());
        AssertSwitchedSilently(player, EnmTmpTeamType.None);

        Assert.Equal(0, player.EnterWanted(Entry));
        AssertSwitchedSilently(player, EnmTmpTeamType.Wanted);
    }

    [Fact]
    public void ADungeonOnAnotherMapSwitchesTheTeamWithoutAnnouncingIt()
    {
        var player = NewPlayer();

        Assert.Equal(0, player.EnterDungeon(Dungeon, 0, 1).Code);
        AssertSwitchedSilently(player, EnmTmpTeamType.Dungeon);
    }

    [Fact]
    public void ADungeonOnTheCurrentMapAnnouncesItsTeam()
    {
        var player = NewPlayer();
        Assert.True(player.Map.BeginEnter(fixture.Data.Dungeons.Dungeon(Dungeon)!.MapId, 0).Ok);
        Assert.Equal(0, player.Map.FinishEnter());

        Assert.Equal(0, player.EnterDungeon(Dungeon, 0, 1).Code);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCCharacterCurTeamRsp>());
        Assert.Equal((int)EnmTmpTeamType.Dungeon, update.CurTeam.TeamType);
    }
}
