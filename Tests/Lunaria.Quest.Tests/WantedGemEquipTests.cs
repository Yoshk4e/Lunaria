using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client fills the Catalyst slots from SCTmpTeamUpdateGemNtf only.</summary>
[Collection("quest-gameplay")]
public sealed class WantedGemEquipTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint Catalyst = 10001;
    private const string QuestUnlockingWanted = "41002";

    private static readonly WantedStepAward CatalystChoice =
        new(201, 901, (uint)EWantedAwardType.AddGemSelect, [Catalyst], Chosen: false) { Gems = [new(Catalyst, 1, false, 1)] };

    private Player NewRun()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { Current = run.Current with { EventDone = true, Awards = [CatalystChoice] } });
        player.DrainGameplayChanges();
        return player;
    }

    private static void AssertEquipAnnounced(Player player)
    {
        var changes = player.DrainGameplayChanges();
        Assert.DoesNotContain(changes, change => change is SCCharacterCurTeamRsp);

        var notice = Assert.Single(changes.OfType<SCTmpTeamUpdateGemNtf>());
        Assert.Equal((uint)EnmTmpTeamType.Wanted, notice.TeamType);
        Assert.Equal(Entry, notice.TmpTeamData.TeamSrc.Src);
        var slot = Assert.Single(notice.TmpTeamData.TeamData.MemberData.SelectMany(member => member.GemSlots), gem => gem.GemItemid != 0);
        Assert.Equal((Catalyst, EnmGemStatus.Valid), (slot.GemItemid, slot.GemState));
    }

    [Fact]
    public void AChosenCatalystIsEquippedAndAnnounced()
    {
        var player = NewRun();

        Assert.Equal(0, player.ChooseWantedAward(Entry, 201, 901, Catalyst, 0).Result);

        AssertEquipAnnounced(player);
    }

    [Fact]
    public void TurningAutoEquipOnEquipsTheCatalystsLeftInTheBag()
    {
        var player = NewRun();
        Assert.Equal(0, player.SetWantedGemAutoEquip(Entry, off: true).Result);
        Assert.Equal(0, player.ChooseWantedAward(Entry, 201, 901, Catalyst, 0).Result);
        Assert.Empty(player.DrainGameplayChanges().OfType<SCTmpTeamUpdateGemNtf>());

        Assert.Equal(0, player.SetWantedGemAutoEquip(Entry, off: false).Result);

        AssertEquipAnnounced(player);
    }
}
