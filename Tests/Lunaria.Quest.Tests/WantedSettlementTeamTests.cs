using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The settlement screen draws its team from the settlement only, the run is gone by then.</summary>
[Collection("quest-gameplay")]
public sealed class WantedSettlementTeamTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint Catalyst = 10001;
    private const string QuestUnlockingWanted = "41002";

    private Player InRun()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { Gems = run.Gems with { Inventory = new Dictionary<uint, uint> { [Catalyst] = 1 } } });
        Assert.Equal(0, player.SetWantedGemAutoEquip(Entry, off: false).Result);
        return player;
    }

    private static void AssertTeam(SCWantedOver settlement, IReadOnlyList<ulong> members)
    {
        Assert.Equal(members, settlement.TeamData.MemberData.Select(member => member.InstId));
        Assert.Equal(settlement.TeamData, settlement.CurTeam.TeamData);
        Assert.Equal((int)EnmTmpTeamType.Wanted, settlement.CurTeam.TeamType);
        Assert.Equal(Entry, settlement.CurTeam.TeamSrc.Src);
        var slot = Assert.Single(settlement.CurTeam.TeamData.MemberData.SelectMany(member => member.GemSlots));
        Assert.Equal((Catalyst, EnmGemStatus.Valid), (slot.GemItemid, slot.GemState));
    }

    [Fact]
    public void TheSettlementCarriesTheTeamAndItsCatalysts()
    {
        var player = InRun();
        var members = player.CurrentTeamMembers();
        Assert.NotEmpty(members);

        var (result, settlement, _) = player.WantedOver();

        Assert.Equal(0, result);
        AssertTeam(settlement!, members);
    }

    [Fact]
    public void ARunEndedFromOutsideStillCarriesItsTeam()
    {
        var player = InRun();
        var members = player.CurrentTeamMembers();
        player.Wanted.Suspend(true);
        player.ReconcileTemporaryTeam();
        Assert.NotEqual(EnmTmpTeamType.Wanted, player.ActiveTemporaryTeam?.Type);

        var (result, settlement, _) = player.WantedOver();

        Assert.Equal(0, result);
        AssertTeam(settlement!, members);
    }
}
