using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class HouseUnlockTests(QuestGameplayFixture fixture)
{
    private const uint Pizzeria = 100100201;
    private const uint OldTower = 100100216;
    private const uint NextIntelHouse = 100100310;

    private Player WithPizzeria(uint level, bool houseListRequested = true)
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "tester", "tester", DateTimeOffset.UnixEpoch);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.TasksBootstrapped = true;
        if (houseListRequested) player.AcceptHouseNotifications();
        var now = player.UtcNow.ToUnixTimeSeconds();
        player.Houses.Load([new HouseState(Pizzeria, EnmHouseState.Open, level, now, 0) { IntelAnchor = now }], null);
        foreach (var currency in new[] { (int)HouseManager.HouseCurrency, (int)fixture.Data.Houses.Get(OldTower)!.PriceMoneyType })
            player.Wallet.Credit(currency, 10_000_000);
        // The loaded house has no income rate yet; settling it announces the full list.
        player.SettleHouseProduction(player.UtcNow);
        player.DrainGameplayChanges();
        return player;
    }

    [Fact]
    public void UpgradingThePizzeriaPutsTheOldTowerOnSale()
    {
        var player = WithPizzeria(level: 1);
        Assert.Equal(EnmHouseState.Invalid, player.Houses.State(OldTower));
        Assert.NotEqual(0, player.BuyHouse(OldTower).Code);
        player.Houses.AddExperience(1_000);
        while (player.Houses.System.Level < fixture.Data.Houses.Level(1, 2)!.RequiredLevel)
            Assert.Equal(0, player.UpgradeHouseSystem());

        Assert.Equal(0, player.UpgradeHouse(Pizzeria).Code);

        var changes = player.DrainGameplayChanges();
        var update = Assert.Single(changes.OfType<SCUpdateHouseInfoNtf>());
        var tower = Assert.Single(update.HouseList);
        Assert.Equal((OldTower, EnmHouseState.Unlocked), (tower.HouseId, tower.State));
        Assert.Equal(EnmHouseState.Invalid, player.Houses.State(NextIntelHouse));
        Assert.Equal(0, player.BuyHouse(OldTower).Code);
    }

    [Fact]
    public void FragmentProgressSurvivesReloadAndUnlocksPurchase()
    {
        const uint fragmentId = 101;
        var fragment = fixture.Data.HouseDispatch.Fragment(fragmentId)!;
        var player = WithPizzeria(level: 1);
        var reason = EnmItemReason.EnmItemChangeHouseDispatchReward;

        player.GrantRewards([new ItemGrant(fragment.ItemId, fragment.LimitNum - 1)], reason);

        Assert.Equal(EnmHouseState.Invalid, player.Houses.State(OldTower));
        var saved = JsonSerializer.Deserialize<HouseSystemState>(JsonSerializer.Serialize(player.Houses.System));
        var restored = WithPizzeria(level: 1);
        restored.Houses.Load(restored.Houses.Houses.Values.ToArray(), saved);
        Assert.Equal(fragment.LimitNum - 1, Assert.Single(restored.Houses.ToSystemInfo().FragmentList).Count);

        restored.GrantRewards([new ItemGrant(fragment.ItemId, 2)], reason);

        var progress = Assert.Single(restored.Houses.ToSystemInfo().FragmentList);
        Assert.Equal(fragmentId, progress.FragId);
        Assert.Equal(fragment.LimitNum, progress.Count);
        Assert.Equal(EnmHouseState.Unlocked, restored.Houses.State(OldTower));
        Assert.Contains(restored.DrainGameplayChanges().OfType<SCUpdateHouseInfoNtf>(),
            update => update.HouseList.Any(house => house.HouseId == OldTower && house.State == EnmHouseState.Unlocked));
        Assert.Equal(0, restored.BuyHouse(OldTower).Code);
    }

    [Fact]
    public void OnlyLandmarksUseTheAssistanceCap()
    {
        var player = WithPizzeria(level: 1);
        var now = player.UtcNow.ToUnixTimeSeconds();
        var houses = fixture.Data.Houses.All.Where(house => fixture.Data.HouseDispatch.Get(house.Id) is not null)
            .OrderByDescending(house => house.HouseType == HouseType.Landmark).ToArray();
        player.Houses.Load(houses.Select(house => new HouseState(house.Id, EnmHouseState.Open, 1, now, 0) { IntelAnchor = now }).ToArray(), null);
        player.Houses.Character = uid => new HouseCharacter((uint)uid, 1, 1, 1);
        Assert.True(houses.Length > fixture.Data.Houses.Grade(1)!.DispatchLimit);

        for (var i = 0; i < houses.Length; i++) Assert.Equal(0, player.DispatchHouse(houses[i].Id, [(ulong)i + 1]).Code);
    }

    [Fact]
    public void SaveWithTheConditionAlreadyMetCatchesUpOnce()
    {
        var player = WithPizzeria(level: 2);

        player.RefreshGlobalUnlocks();
        Assert.Single(player.DrainGameplayChanges().OfType<SCUpdateHouseInfoNtf>());
        Assert.Equal(EnmHouseState.Unlocked, player.Houses.State(OldTower));

        player.RefreshGlobalUnlocks();
        Assert.Empty(player.DrainGameplayChanges().OfType<SCUpdateHouseInfoNtf>());
    }

    [Fact]
    public void HouseNotificationsWaitForTheHouseListRequest()
    {
        var player = WithPizzeria(level: 2, houseListRequested: false);

        player.RefreshGlobalUnlocks();
        Assert.Equal(0, player.BuyHouse(OldTower).Code);
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCUpdateHouseInfoNtf or SCHouseSysChangeNtf);
        Assert.Equal(EnmHouseState.Open, player.Houses.State(OldTower));

        player.AcceptHouseNotifications();
        player.Houses.AddExperience(1_000);
        Assert.Equal(0, player.UpgradeHouseSystem());
        Assert.Contains(player.DrainGameplayChanges(), change => change is SCHouseSysChangeNtf);
    }

    [Fact]
    public void HouseNotificationsWaitAgainAfterADungeonOnItsOwnMap()
    {
        var player = WithPizzeria(level: 2);
        Assert.Equal(0, EnterFirstDungeon(player, ownMap: true));

        player.RefreshGlobalUnlocks();
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCUpdateHouseInfoNtf or SCHouseSysChangeNtf);
        Assert.Equal(EnmHouseState.Unlocked, player.Houses.State(OldTower));

        player.AcceptHouseNotifications();
        player.Houses.AddExperience(1_000);
        Assert.Equal(0, player.UpgradeHouseSystem());
        Assert.Contains(player.DrainGameplayChanges(), change => change is SCHouseSysChangeNtf);
    }

    [Fact]
    public void OpenWorldDungeonKeepsHouseNotifications()
    {
        var player = WithPizzeria(level: 2);
        Assert.Equal(0, EnterFirstDungeon(player, ownMap: false));

        player.RefreshGlobalUnlocks();
        Assert.Single(player.DrainGameplayChanges().OfType<SCUpdateHouseInfoNtf>());
    }

    /// <summary>Enters the first dungeon open to this player, either on its own map or in the open world.</summary>
    private int EnterFirstDungeon(Player player, bool ownMap)
    {
        player.Progress.Load(60, 0, 0, 240, player.UtcNow);
        return fixture.Data.Dungeons.Dungeons.Where(row => fixture.Data.Maps.IsScriptedWorld(row.MapId) == ownMap)
            .Select(row => player.EnterDungeon(row.Id, row.RewardDrop.FirstOrDefault(), 1).Code)
            .DefaultIfEmpty(-1).FirstOrDefault(code => code == 0, -1);
    }
}
