using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client offers an NPC for as long as the server lists it in the room.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRoomNpcTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint ShopStep = 4;
    private const uint ShopRoom = 15;
    private const uint RecoveryNpc = 1304;
    private const uint Shop = 101;
    private const uint AdventureStep = 7;
    private const uint AdventureRoom = 18;
    private const uint AdventureNpc = 1005;
    private const uint Adventure = 100;
    private const string QuestUnlockingWanted = "41002";

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    private Player InRoom(uint step, uint room, bool eventDone)
    {
        var player = NewPlayer();
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Step = step,
            Current = run.Current with {
                ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, step).Single().Id, EventId = room, EventDone = eventDone
            }
        });
        player.DrainGameplayChanges();
        return player;
    }

    [Fact]
    public void ARoomRestoresTheTeamOnce()
    {
        var player = InRoom(ShopStep, ShopRoom, eventDone: true);
        var member = player.CurrentTeamMembers().First();
        player.SetTeamCharacterVitals(member, hp: 1);
        player.DrainGameplayChanges();

        Assert.Equal(0, player.WantedRecover());

        Assert.Equal(player.TeamCharacterMaxHp(member), player.TeamCharacterHp(member));
        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCWantedNpcNtf>());
        Assert.Equal([RecoveryNpc], update.RemoveIds);
        Assert.Empty(update.AddIds);

        player.SetTeamCharacterVitals(member, hp: 1);
        Assert.Equal((int)EnmTextCode.EnmTextWantedRecoverFinished, player.WantedRecover());
        Assert.Equal(1, player.TeamCharacterHp(member));
    }

    [Fact]
    public void AUsedRecoveryStaysUsedAfterALogin()
    {
        var player = InRoom(ShopStep, ShopRoom, eventDone: true);
        Assert.Equal(0, player.WantedRecover());

        var save = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = NewPlayer();
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(save));

        Assert.DoesNotContain(restored.Wanted.Npcs(), npc => npc.Id == RecoveryNpc);
    }

    [Fact]
    public void ARoomWithoutARecoveryRefusesIt()
    {
        var player = NewPlayer();
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        Assert.Equal((int)EnmTextCode.EnmTextWantedRecoverNotExists, player.WantedRecover());
    }

    [Fact]
    public void TheShopStaysOpenWithItsWholeStockAfterTheRecovery()
    {
        var player = InRoom(ShopStep, ShopRoom, eventDone: true);
        Assert.Equal(0, player.WantedRecover());

        var groups = fixture.Data.WantedShops.Groups(Shop);
        Assert.Equal(groups.Sum(group => (int)group.Count), player.QueryWantedShop(Shop)!.GoodsList.Count);
    }

    [Fact]
    public void AFinishedAdventureLeavesTheRoomAndOpensTheDoor()
    {
        var player = InRoom(AdventureStep, AdventureRoom, eventDone: false);
        Assert.Contains(player.Wanted.Npcs(), npc => npc.Id == AdventureNpc);
        FinishAdventure(player);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCWantedNpcNtf>());
        Assert.Equal([AdventureNpc], update.RemoveIds);
        Assert.Contains(update.AddIds, npc => npc.EventTo != 0);
        Assert.DoesNotContain(player.Wanted.Npcs(), npc => npc.Id == AdventureNpc);
    }

    [Fact]
    public void ALeftAdventureKeepsItsNpc()
    {
        var player = InRoom(AdventureStep, AdventureRoom, eventDone: false);
        var head = fixture.Data.Wanted.Adventure(Adventure)!.ContentHeadId;
        var content = fixture.Data.Wanted.AdventureContent(head)!;

        Assert.Equal((0, false), Advance(player, head, LastDialogOf(content.DialogId.First())));

        Assert.Contains(player.Wanted.Npcs(), npc => npc.Id == AdventureNpc);
    }

    private void FinishAdventure(Player player)
    {
        var next = fixture.Data.Wanted.Adventure(Adventure)!.ContentHeadId;

        for (var completed = false; !completed;)
        {
            var content = fixture.Data.Wanted.AdventureContent(next)!;
            var dialog = content.Type == WantedAdventureContentType.Choice ? content.DialogId.First() : LastDialogOf(content.DialogId.First());
            Assert.True(fixture.Data.Wanted.TryAdvanceAdventure(Adventure, content.Id, dialog, out next));

            (var code, completed) = Advance(player, content.Id, dialog);
            Assert.Equal((0, next == 0), (code, completed));
        }
    }

    private static (int Code, bool Completed) Advance(Player player, uint content, uint dialog)
    {
        var result = player.ResolveWantedAdventure(Adventure, content, dialog);
        return (result.Result, result.Completed);
    }

    private uint LastDialogOf(uint dialog)
    {
        while (fixture.Data.Wanted.AdventureDialog(dialog) is { NextId: not 0 } row) dialog = row.NextId;
        return dialog;
    }
}
