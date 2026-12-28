using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MonthCardVoucherTests(QuestGameplayFixture fixture)
{
    private const uint Voucher = 60300001;
    private const uint Card = 2001;
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task BagUseActivatesTheCard()
    {
        var player = new Player(1, fixture.Data);
        using var operation = player.BeginOperation(Now);
        GiveVoucher(player);
        var context = new NetContext(player, null!, null!, null!, fixture.Data, null!);

        var reply = await new HandleItemUseCount().OnPacket(context, new CSItemUseCount { ItemId = Voucher, ItemNum = 1 });

        Assert.Equal(0, reply.Result);
        Assert.Equal(1u, reply.Success);
        Assert.Equal(0u, player.Bag.CountOf(Voucher));
        var expiry = GameDay.Start(Now).AddDays(30);
        Assert.Equal(expiry, player.MonthCards.Cards[Card].OverdueAt);
        var messages = player.DrainGameplayChanges();
        var card = Assert.Single(messages.OfType<SCMonthCardDeliverNtf>()).Card;
        Assert.Equal((Card, (ulong)expiry.ToUnixTimeSeconds()), (card.CardId, card.ExpireTime));
        Assert.Equal(Card, Assert.Single(messages.OfType<SCMonthCardDailyRewardNtf>()).CardId);
        Assert.Equal(300, player.Wallet.Balance((int)MoneyType.RmbDiamond));
        Assert.Equal(90, player.Wallet.Balance((int)MoneyType.BindDiamond));
    }

    [Fact]
    public void RenewalKeepsTheCurrentDailyClaim()
    {
        var player = new Player(1, fixture.Data);
        using var operation = player.BeginOperation(Now);
        GiveVoucher(player);
        var expiry = GameDay.Start(Now).AddDays(30);
        player.MonthCards.Load([(Card, expiry.ToUnixTimeSeconds(), Now.ToUnixTimeSeconds())]);

        Assert.Equal(0, player.UseItem(Voucher, 1, []).Code);

        Assert.Equal(0u, player.Bag.CountOf(Voucher));
        Assert.Equal(expiry.AddDays(30), player.MonthCards.Cards[Card].OverdueAt);
        Assert.Equal(Now, player.MonthCards.Cards[Card].RewardAt);
        Assert.Equal(300, player.Wallet.Balance((int)MoneyType.RmbDiamond));
        Assert.Equal(0, player.Wallet.Balance((int)MoneyType.BindDiamond));
        Assert.DoesNotContain(player.DrainGameplayChanges(), message => message is SCMonthCardDailyRewardNtf);
    }

    [Fact]
    public void RejectedVoucherRemainsInTheBag()
    {
        var player = new Player(1, fixture.Data);
        using var operation = player.BeginOperation(Now);
        GiveVoucher(player);
        var expiry = GameDay.Start(Now).AddDays(180);
        player.MonthCards.Load([(Card, expiry.ToUnixTimeSeconds(), Now.ToUnixTimeSeconds())]);
        var before = player.MonthCards.Cards[Card];

        var outcome = player.UseItem(Voucher, 1, []);

        Assert.Equal((int)EnmTextCode.EnmTextMonthCardDayUplimit, outcome.Code);
        Assert.Equal(0u, outcome.Used);
        Assert.Equal(1u, player.Bag.CountOf(Voucher));
        Assert.Equal(before, player.MonthCards.Cards[Card]);
        Assert.Empty(player.DrainGameplayChanges());
    }

    private static void GiveVoucher(Player player)
    {
        player.GrantRewards([new ItemGrant(Voucher, 1)], EnmItemReason.EnmItemChangeGm);
        player.DrainGameplayChanges();
    }
}
