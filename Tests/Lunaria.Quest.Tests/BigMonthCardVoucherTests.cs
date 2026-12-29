using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BigMonthCardVoucherTests(QuestGameplayFixture fixture)
{
    private const uint PaidVoucher = 60400001;
    private const uint PrimeVoucher = 60400002;
    private const uint PrimeRewardCrate = 60200007;
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(PaidVoucher, EnmBigMonthCardGrade.Paid, 0u, 0L)]
    [InlineData(PrimeVoucher, EnmBigMonthCardGrade.Prime, 2u, 600L)]
    public async Task VoucherActivatesItsGrade(uint item, EnmBigMonthCardGrade grade, uint crates, long diamonds)
    {
        var player = new Player(1, fixture.Data);
        using var operation = player.BeginOperation(Now);
        player.GrantRewards([new ItemGrant(item, 2)], EnmItemReason.EnmItemChangeGm);
        player.DrainGameplayChanges();
        var currency = (int)MoneyType.BindDiamond;
        var balance = player.Wallet.Balance(currency);
        var context = new NetContext(player, null!, null!, null!, fixture.Data, null!);
        var handler = new HandleItemUseCount();
        var request = new CSItemUseCount { ItemId = item, ItemNum = 1 };

        var reply = await handler.OnPacket(context, request);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1u, reply.Success);
        Assert.Equal(1u, player.Bag.CountOf(item));
        Assert.Equal(crates, player.Bag.CountOf(PrimeRewardCrate));
        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCBigMonthCardDataNtf>());
        Assert.Equal(grade, update.Data.Grade);
        Assert.Equal(grade == EnmBigMonthCardGrade.Prime ? fixture.Data.BigMonthCards.PrimeLevels : 0u, update.Data.Level);

        var duplicate = await handler.OnPacket(context, request);
        Assert.NotEqual(0, duplicate.Result);
        Assert.Equal(1u, player.Bag.CountOf(item));
        Assert.Equal(crates, player.Bag.CountOf(PrimeRewardCrate));
        Assert.Equal(balance + diamonds, player.Wallet.Balance(currency));
    }

    [Fact]
    public void VoucherStaysInBagAfterPurchaseWindowCloses()
    {
        var player = new Player(1, fixture.Data);
        var period = fixture.Data.BigMonthCards.Active(Now)!;
        using var operation = player.BeginOperation(period.BuyEnd);
        player.GrantRewards([new ItemGrant(PrimeVoucher, 1)], EnmItemReason.EnmItemChangeGm);

        var result = player.UseItem(PrimeVoucher, 1, []);

        Assert.Equal((int)EnmTextCode.EnmTextBigMonthCardBuyTimeOver, result.Code);
        Assert.Equal(1u, player.Bag.CountOf(PrimeVoucher));
        Assert.Equal(EnmBigMonthCardGrade.None, player.BigMonthCards.State(period.Row.Id).Grade);
    }
}
