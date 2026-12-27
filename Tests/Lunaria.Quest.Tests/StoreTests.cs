using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoreTests(QuestGameplayFixture fixture) : IDisposable
{
    private const uint Gifts = (uint)ChargeType.StoreGift;
    private const uint Items = (uint)ChargeType.StoreItem;
    private const uint Character = 1503;
    private const uint Trait = 11801503;
    private const uint TraitGood = 30007;
    private static readonly DateTimeOffset Start = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private (Player Player, Clock Clock) Role(MoneyType currency, uint amount)
    {
        var clock = new Clock();
        var player = new Player(1, fixture.Data, clock);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantRewards([new ItemGrant(fixture.Data.Items.CurrencyItemFor((int)currency)!.Value, amount)],
            EnmItemReason.EnmItemChangeGm);
        return (player, clock);
    }

    public void Dispose() => fixture.UseCheckout(ChargeCheckout.BindDiamond);

    private static StoreGoodsInfo Info(Player player, uint tab, uint id) => player.StoreGoods(tab).Single(good => good.Id == id);

    [Fact]
    public void GiftsFollowTheirShelfDates()
    {
        var (player, clock) = Role(MoneyType.RmbDiamond, 0);
        Assert.Equal([11003u, 11004u, 11005u, 11006u, 11007u, 11008u, 11009u], player.StoreGoods(Gifts).Select(good => good.Id));

        clock.Now = new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal([11001u, 11002u, 11003u, 11004u, 11005u, 11006u, 11007u], player.StoreGoods(Gifts).Select(good => good.Id));
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotExsit, player.BuyChargeGoods(210003, 0).Code);
        Assert.Equal(33, player.StoreGoods(Items).Count);
    }

    [Fact]
    public void UnlimitedGoodIsBoughtInBulk()
    {
        var (player, _) = Role(MoneyType.ThoughtFrags, 30);
        var info = Info(player, Items, 30001);
        Assert.Equal(((uint)StoreLimitType.Unlimited, 2u, 0u, true),
            (info.LimitType, info.LimitCountOnce, info.RemainingCount, info.RequirementMet));

        Assert.Equal((int)EnmTextCode.EnmTextMoneyNotEnough, player.BuyStoreGoods(Items, 30001, 3).Code);
        Assert.Equal((int)EnmTextCode.EnmTextChargeInvalidParam, player.BuyStoreGoods(Items, 30001, 0).Code);
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotExsit, player.BuyStoreGoods(Gifts, 30001, 1).Code);
        Assert.Equal(30, player.Wallet.Balance((int)MoneyType.ThoughtFrags));

        Assert.Equal(0, player.BuyStoreGoods(Items, 30001, 2).Code);
        Assert.Equal(6, player.Wallet.Balance((int)MoneyType.ThoughtFrags));
        Assert.Equal(2ul, (ulong)player.Bag.CountOf(21100002));
    }

    [Fact]
    public void MonthlyLimitSurvivesTheSaveAndResetsWithTheMonth()
    {
        var (player, _) = Role(MoneyType.GachaByproducts, 1000);
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotEnough, player.BuyStoreGoods(Items, 30010, 6).Code);
        Assert.Equal(0, player.BuyStoreGoods(Items, 30010, 4).Code);

        var saved = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var clock = new Clock();
        var restored = new Player(1, fixture.Data, clock);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(saved));
        Assert.Equal(1u, Info(restored, Items, 30010).RemainingCount);
        Assert.Equal(0, restored.BuyStoreGoods(Items, 30010, 1).Code);
        Assert.Equal(0u, Info(restored, Items, 30010).RemainingCount);
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotEnough, restored.BuyStoreGoods(Items, 30010, 1).Code);

        clock.Now = Start.AddMonths(1);
        Assert.Equal(5u, Info(restored, Items, 30010).RemainingCount);
    }

    [Fact]
    public void GiftPackGivesItsContents()
    {
        var (player, clock) = Role(MoneyType.RmbDiamond, 1000);
        var coins = player.Wallet.Coin;
        Assert.Equal(0, player.BuyStoreGoods(Gifts, 11003, 1).Code);
        Assert.Equal(880, player.Wallet.Balance((int)MoneyType.RmbDiamond));
        Assert.Equal((8ul, 8ul), ((ulong)player.Bag.CountOf(11201003), (ulong)player.Bag.CountOf(12240001)));
        Assert.Equal(coins + 75000, player.Wallet.Coin);
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotEnough, player.BuyStoreGoods(Gifts, 11003, 1).Code);

        clock.Now = Start.AddDays(7);
        Assert.Equal(0, player.BuyStoreGoods(Gifts, 11003, 1).Code);
    }

    [Fact]
    public void ChargedGiftIsSoldOnceThroughItsOrder()
    {
        var (player, _) = Role(MoneyType.BindDiamond, 3000);
        Assert.Equal((int)EnmTextCode.EnmTextChargeInvalidParam, player.BuyStoreGoods(Gifts, 11008, 1).Code);

        var order = player.BuyChargeGoods(210003, 1);
        Assert.Equal((0, 980u), (order.Code, order.Price));
        Assert.Equal(10ul, (ulong)player.Bag.CountOf(21100002));
        Assert.Equal(0u, Info(player, Gifts, 11008).RemainingCount);

        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotEnough, player.BuyChargeGoods(210003, 2).Code);
        Assert.Equal(2020, player.Wallet.Balance((int)MoneyType.BindDiamond));
    }

    [Fact]
    public void FreeCheckoutDeliversWithoutDebit()
    {
        fixture.UseCheckout(ChargeCheckout.Free);
        var (player, _) = Role(MoneyType.BindDiamond, 1);

        Assert.Contains(fixture.Data.Charge.Offered, row => row.ChargeType == ChargeType.BigMonthCard);

        Assert.Equal(0, player.BuyChargeGoods(210003, 1).Code);
        Assert.Equal(10ul, (ulong)player.Bag.CountOf(21100002));
        Assert.Equal((int)EnmTextCode.EnmTextGiftGoodsNotEnough, player.BuyChargeGoods(210003, 2).Code);
        Assert.Equal(1, player.Wallet.Balance((int)MoneyType.BindDiamond));

        var card = fixture.Data.Charge.Offered.First(row => row.ChargeType == ChargeType.MonthCard);
        Assert.Equal(0, player.BuyChargeGoods(card.Id, 3).Code);
        var pack = player.BuyChargeGoods(100001, 4);
        Assert.Equal((0, 0u), (pack.Code, pack.Price));
        Assert.NotNull(pack.Delivery);
        Assert.False(player.IsFirstChargeOf(100001));
    }

    [Fact]
    public void TraitItemNeedsItsCharacterAndStopsOnceTraitsAreFilled()
    {
        var (player, _) = Role(MoneyType.ThoughtFrags, 5000);
        var locked = Info(player, Items, TraitGood);
        Assert.Equal((false, (uint)StoreRequirementType.CharacterOwned), (locked.RequirementMet, locked.RequirementType));
        Assert.Equal(Character.ToString(), Assert.Single(locked.RequirementParam).ToStringUtf8());
        Assert.Equal((int)EnmTextCode.EnmTextStoreNotPurchasable, player.BuyStoreGoods(Items, TraitGood, 1).Code);

        player.GrantRewards([new ItemGrant(fixture.Data.Items.CharacterCardFor(Character)!.Value, 1)], EnmItemReason.EnmItemChangeGm);
        Assert.Equal((true, 0u), (Info(player, Items, TraitGood).RequirementMet, Info(player, Items, TraitGood).RequirementType));

        player.GrantRewards([new ItemGrant(Trait, 6)], EnmItemReason.EnmItemChangeGm);
        player.ActivateConstellation(player.Characters.InstanceOf(Character)!.InstId, 1);
        Assert.Equal(5ul, (ulong)player.Bag.CountOf(Trait));
        Assert.False(Info(player, Items, TraitGood).RequirementMet);
        Assert.Equal((int)EnmTextCode.EnmTextStoreNotPurchasable, player.BuyStoreGoods(Items, TraitGood, 1).Code);
    }

    [Fact]
    public void MoneyPacksLoseTheirFirstPurchaseBonusOnceBought()
    {
        var (player, _) = Role(MoneyType.BindDiamond, 60);
        Assert.Equal([1001u, 1002u, 1003u, 1004u, 1005u, 1006u], player.MoneyChargeGoods().Select(pack => pack.Id));
        Assert.All(player.MoneyChargeGoods(), pack => Assert.True(pack.IsFirstCharge));

        Assert.Equal(0, player.BuyChargeGoods(100001, 0).Code);
        Assert.Equal([1001u], player.MoneyChargeGoods().Where(pack => !pack.IsFirstCharge).Select(pack => pack.Id));
    }
}
