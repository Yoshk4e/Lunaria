using System.Text.Json;
using System.Text.Json.Nodes;
using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SignGiftTests(QuestGameplayFixture fixture)
{
    private const uint Gift = 1001;
    private const uint Goods = 400001;
    private const uint FirstDayItem = 12230001;
    private static readonly DateTimeOffset Start = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private (Player Player, Clock Clock) Role(uint diamonds = 100)
    {
        var clock = new Clock();
        var player = new Player(1, fixture.Data, clock);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        var item = fixture.Data.Items.CurrencyItemFor((int)MoneyType.BindDiamond)!.Value;
        player.GrantRewards([new ItemGrant(item, diamonds)], EnmItemReason.EnmItemChangeGm);
        return (player, clock);
    }

    [Fact]
    public void UnpurchasedGiftIsListedAsPermanent()
    {
        var gift = Assert.Single(Role().Player.SignGiftData().Gifts);
        Assert.Equal(Gift, gift.GiftId);
        Assert.False(gift.Purchased);
        Assert.Equal([1u, 2u, 3u], gift.Rewards.Select(row => row.Day));
        Assert.Equal((0ul, 0ul, 0ul), (gift.OnShelfTime, gift.PurchaseEndTime, gift.TakeDownTime));
    }

    [Fact]
    public void EachAttendedDayUnlocksOneReward()
    {
        var (player, clock) = Role();
        Assert.Equal((int)EnmTextCode.EnmTextSignGiftNotPurchased, player.ClaimSignGift(Gift).Result);
        Assert.Equal((int)EnmTextCode.EnmTextSignGiftIdInvalid, player.ClaimSignGift(9).Result);

        var order = player.BuyChargeGoods(Goods, 0);
        Assert.Equal((0, 60u), (order.Code, order.Price));
        Assert.Equal(3ul, (ulong)player.Bag.CountOf(FirstDayItem));
        Assert.Equal((int)EnmTextCode.EnmTextSignGiftAlreadyPurchased, player.BuyChargeGoods(Goods, 0).Code);
        Assert.Equal((int)EnmTextCode.EnmTextSignGiftNoClaimable, player.ClaimSignGift(Gift).Result);

        clock.Now = Start.AddDays(5);
        var second = player.ClaimSignGift(Gift);
        Assert.Equal(0, second.Result);
        Assert.Equal(2u, second.Gift.TotalDays);
        Assert.Equal([true, true, false], second.Gift.Rewards.Select(row => row.Claimed));
        Assert.Equal(2, second.GotItems.Count);

        clock.Now = Start.AddDays(6);
        Assert.Equal(3u, Assert.Single(player.SignGiftData().Gifts).TotalDays);
        Assert.Equal(3u, player.ClaimSignGift(Gift).Gift.TotalDays);
        clock.Now = Start.AddDays(7);
        Assert.Equal((int)EnmTextCode.EnmTextSignGiftNoClaimable, player.ClaimSignGift(Gift).Result);
        Assert.Empty(player.SignGiftData().Gifts);
    }

    [Fact]
    public void PurchaseWithoutDiamondsChangesNothing()
    {
        var (player, _) = Role(diamonds: 59);
        Assert.NotEqual(0, player.BuyChargeGoods(Goods, 0).Code);
        Assert.False(Assert.Single(player.SignGiftData().Gifts).Purchased);
    }

    [Fact]
    public void PurchaseSurvivesSaveAndOlderSavesStillLoad()
    {
        var (player, _) = Role();
        Assert.Equal(0, player.BuyChargeGoods(Goods, 0).Code);
        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        restored.SignGifts.Load(RoleSaveMigrations.Read(json).SignGifts);
        Assert.Equal(player.SignGifts.Save.Purchased, restored.SignGifts.Save.Purchased);

        var old = JsonNode.Parse(json)!.AsObject();
        Assert.True(old.Remove(old.Single(row => row.Key.Equals("SignGifts", StringComparison.OrdinalIgnoreCase)).Key));
        Assert.Empty(RoleSaveMigrations.Read(old.ToJsonString()).SignGifts.Purchased);
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("zh_CN", true)]
    [InlineData("pt-BR", true)]
    [InlineData("", false)]
    [InlineData("fr FR", false)]
    [InlineData("é", false)]
    [InlineData("abcdefghijklmnopqrstuvwxyz01234", true)]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345", false)]
    public void LanguageKeyFollowsProtocolRules(string key, bool valid) =>
        Assert.Equal(valid, HandleClientState.ValidLanguage(ByteString.CopyFromUtf8(key)));
}
