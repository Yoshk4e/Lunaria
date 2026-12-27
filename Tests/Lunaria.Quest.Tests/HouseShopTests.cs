using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class HouseShopTests(QuestGameplayFixture fixture)
{
    private const int Currency = (int)MoneyType.HouseCoins;

    [Fact]
    public void PurchaseAndSoldOutStatusSurviveReload()
    {
        var clock = new ShopClock();
        var player = NewPlayer(clock);
        var initial = player.GetHouseShop();
        Assert.Equal(3, initial.GoodsList.Count);
        Assert.Equal(3, initial.GoodsList.Select(good => good.ItemId).Distinct().Count());
        var offer = initial.GoodsList.First(good => !fixture.Data.Items.IsCurrency(good.ItemId));
        var itemCount = player.Bag.CountOf(offer.ItemId);
        var balance = player.Wallet.Balance(Currency);

        var (code, info, _) = player.BuyHouseShopGood(offer.ItemId);

        Assert.Equal(0, code);
        Assert.Equal(balance - offer.Price, player.Wallet.Balance(Currency));
        Assert.Equal((ulong)itemCount + offer.ItemCount, (ulong)player.Bag.CountOf(offer.ItemId));
        Assert.True(info!.GoodsList.Single(good => good.ItemId == offer.ItemId).IsBought);

        var saved = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data, clock);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(saved));
        Assert.Equal(info, restored.GetHouseShop());
        Assert.Equal((int)EnmTextCode.EnmTextHouseShopGoodsAlreadyBought, restored.BuyHouseShopGood(offer.ItemId).Code);
        Assert.Equal(balance - offer.Price, restored.Wallet.Balance(Currency));
    }

    [Fact]
    public void RefreshPriceResetsWithoutReplacingStock()
    {
        var clock = new ShopClock();
        var player = NewPlayer(clock);
        var balance = player.Wallet.Balance(Currency);
        Assert.Equal(0u, player.GetHouseShop().MemberShip.RefreshCost);

        var free = player.RefreshHouseShop();
        Assert.Equal(0, free.Code);
        Assert.Equal(balance, player.Wallet.Balance(Currency));
        Assert.Equal(100_000u, free.Info!.MemberShip.RefreshCost);

        var paid = player.RefreshHouseShop();
        Assert.Equal(0, paid.Code);
        Assert.Equal(balance - 100_000, player.Wallet.Balance(Currency));
        Assert.Equal(110_000u, paid.Info!.MemberShip.RefreshCost);

        clock.Now = clock.Now.AddDays(1);
        var update = Assert.Single(player.AdvanceTime(clock.Now).OfType<SCUpdateHouseShopInfoNtf>());
        Assert.Equal(0u, update.MemberShip.RefreshCost);
        Assert.Equal(paid.Info.GoodsList, player.GetHouseShop().GoodsList);
    }

    [Fact]
    public void MembershipUpgradeAddsAUniqueSlotAndKeepsPurchasedStock()
    {
        var player = NewPlayer(new ShopClock());
        var initial = player.GetHouseShop();
        var threshold = fixture.Data.Houses.Shop.Level(1).Exp;
        player.Houses.LoadShop(player.Houses.Shop with { Experience = threshold - 1 });
        var offer = initial.GoodsList[0];

        var (code, info, _) = player.BuyHouseShopGood(offer.ItemId);

        Assert.Equal(0, code);
        Assert.Equal(2u, info!.MemberShip.Level);
        Assert.Equal(4, info.GoodsList.Select(good => good.ItemId).Distinct().Count());
        Assert.True(info.GoodsList.Single(good => good.ItemId == offer.ItemId).IsBought);
        Assert.All(initial.GoodsList, old => Assert.Contains(info.GoodsList, good => good.ItemId == old.ItemId));
    }

    [Fact]
    public void InsufficientCurrencyLeavesStockAndRefreshPriceIntact()
    {
        var player = new Player(1, fixture.Data, new ShopClock());
        Assert.Equal(0, player.RefreshHouseShop().Code);
        var before = player.GetHouseShop();
        var currencyError = (int)EnmTextCode.EnmTextHouseShopCurrencyNotEnough;

        Assert.Equal(currencyError, player.BuyHouseShopGood(before.GoodsList[0].ItemId).Code);
        Assert.Equal(currencyError, player.RefreshHouseShop().Code);
        Assert.Equal(before, player.GetHouseShop());
    }

    private Player NewPlayer(TimeProvider time)
    {
        var player = new Player(1, fixture.Data, time);
        player.GrantStarterState();
        player.Wallet.Credit(Currency, 1_000_000);
        return player;
    }

    private sealed class ShopClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
