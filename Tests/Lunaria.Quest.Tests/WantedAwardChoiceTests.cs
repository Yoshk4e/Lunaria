using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>
/// The client opens the choice of a Privilege Card, a Memento or a Catalyst on SCWantedAwardNtf only, shows one award of
/// each type per message.
/// </summary>
[Collection("quest-gameplay")]
public sealed class WantedAwardChoiceTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const string QuestUnlockingWanted = "41002";

    // Two awards of the same group, as an effect and a room can both grant one.
    private static readonly WantedStepAward[] TwoChoices = [
        new(203, 901, (uint)EWantedAwardType.AddRelicSelect, [2001, 2002, 2003], Chosen: false),
        new(203, 902, (uint)EWantedAwardType.AddRelicSelect, [2004, 2005, 2006], Chosen: false)
    ];

    private Player NewRun(bool eventDone, params WantedStepAward[] awards)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { Current = run.Current with { EventDone = eventDone, Awards = awards } });
        player.DrainGameplayChanges();
        return player;
    }

    private static CmdWantedStepAward? Offered(Player player) =>
        player.DrainGameplayChanges().OfType<SCWantedAwardNtf>().SingleOrDefault()?.AwardList.Single();

    [Fact]
    public void ACompletedEventOffersItsChoice()
    {
        var player = NewRun(eventDone: false);

        Assert.True(player.Wanted.OnBattleEnded(success: true).Completed);

        var pending = player.Wanted.CaptureRun()!.Current.Awards.First(award => !award.Chosen);
        Assert.Equal(pending.Uid, player.Wanted.TakeAwardOffer()!.Uid);
        Assert.Null(player.Wanted.TakeAwardOffer());
    }

    [Fact]
    public void ChoicesAreOfferedOneAfterTheOther()
    {
        var player = NewRun(eventDone: true, TwoChoices);
        Assert.Equal(901UL, player.Wanted.AwardOffer()!.Uid);

        var first = player.ChooseWantedAward(Entry, 203, 901, 2002, 0);
        Assert.Equal((0, false), (first.Result, first.Finished));
        Assert.Equal(902UL, Offered(player)!.Uid);

        var second = player.ChooseWantedAward(Entry, 203, 902, 2005, 0);
        Assert.Equal((0, true), (second.Result, second.Finished));
        Assert.Null(Offered(player));
        Assert.Null(player.Wanted.AwardOffer());
        Assert.Equal([2002u, 2005u], player.Wanted.ToResource().RelicsIds.Order());
    }

    [Fact]
    public void AnOptionThatIsNotOfferedIsRefused()
    {
        var player = NewRun(eventDone: true, TwoChoices);

        Assert.NotEqual(0, player.ChooseWantedAward(Entry, 203, 901, 2005, 0).Result);
        Assert.Equal(901UL, player.Wanted.AwardOffer()!.Uid);
    }

    [Fact]
    public void AnAwardGrantedBeforeTheEventEndsIsOfferedAfterwards()
    {
        var player = NewRun(eventDone: false, TwoChoices[0]);
        Assert.Null(player.Wanted.AwardOffer());

        Assert.True(player.Wanted.OnBattleEnded(success: true).Completed);

        Assert.Equal(901UL, player.Wanted.TakeAwardOffer()!.Uid);
    }

    [Fact]
    public void ARefreshRedrawsOnlyTheOfferedChoiceAndCountsDown()
    {
        const uint relicAllowingOneRefresh = 2001;
        var player = NewRun(eventDone: true, TwoChoices);
        player.Wanted.Load([], player.Wanted.CaptureRun()! with { Relics = [relicAllowingOneRefresh] });

        var offer = player.Wanted.AwardOffer()!;
        Assert.Equal((1u, 1u), (offer.RefreshNum, offer.RefreshMax));

        var reply = player.RefreshWantedAward(Entry, offer.Id, offer.Uid);
        Assert.Equal(0, reply.Result);
        var refreshed = Assert.Single(reply.AwardList);
        Assert.Equal((offer.Uid, 0u, 1u), (refreshed.Uid, refreshed.RefreshNum, refreshed.RefreshMax));
        Assert.Null(Offered(player));

        Assert.NotEqual(0, player.RefreshWantedAward(Entry, offer.Id, offer.Uid).Result);
    }
}
