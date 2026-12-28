using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedRecoveryTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint ShopStep = 4;
    private const uint ShopRoom = 15;
    private const uint RecoveryNpc = 1304;
    private const uint Shop = 101;
    private const string QuestUnlockingWanted = "41002";

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    private Player InShopRoom()
    {
        var player = NewPlayer();
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Step = ShopStep,
            Current = run.Current with {
                ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, ShopStep).Single().Id, EventId = ShopRoom, EventDone = true
            }
        });
        player.DrainGameplayChanges();
        return player;
    }

    [Fact]
    public void ARoomRestoresTheTeamOnce()
    {
        var player = InShopRoom();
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
        var player = InShopRoom();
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
        var player = InShopRoom();
        Assert.Equal(0, player.WantedRecover());

        var groups = fixture.Data.WantedShops.Groups(Shop);
        Assert.Equal(groups.Sum(group => (int)group.Count), player.QueryWantedShop(Shop)!.GoodsList.Count);
    }
}
