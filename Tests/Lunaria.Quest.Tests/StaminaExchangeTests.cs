using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StaminaExchangeTests(QuestGameplayFixture fixture)
{
    private const uint IntelExchange = 1;
    private const uint CommonExchange = 2;
    private const uint IntelLimitGroup = 601;
    private const uint CommonLimitGroup = 701;
    private const int Currency = (int)MoneyType.BindDiamond;
    private const int Grant = 60;

    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(IntelExchange, IntelLimitGroup, 3u, 60, false)]
    [InlineData(IntelExchange, IntelLimitGroup, 4u, 120, true)]
    [InlineData(CommonExchange, CommonLimitGroup, 1u, 60, false)]
    [InlineData(CommonExchange, CommonLimitGroup, 2u, 120, true)]
    public void ExchangeUsesTheCurrentPriceTierAndNotifiesTheClient(
        uint exchange, uint group, uint used, int price, bool exactCap)
    {
        var player = NewPlayer();
        var stamina = exactCap ? player.Progress.StaminaMax - Grant : 0;
        var risk = exactCap ? fixture.Data.HouseDispatch.RiskLimit - Grant : 0;
        SetMeters(player, stamina, risk);
        player.Limits.Load([(group, used, Now)]);

        var result = player.ExchangeStamina(exchange);

        Assert.Equal(0, result.Result);
        Assert.Equal(exchange, result.ExchangeId);
        var changes = player.DrainGameplayChanges();
        var money = Assert.Single(changes.OfType<SCMoneyUpdate>());
        Assert.Equal(Currency, money.Type);
        Assert.Equal(1_000L - price, money.Amount);
        var quota = Assert.Single(Assert.Single(changes.OfType<SCLimitGroupNtf>()).Groups);
        Assert.Equal(group, quota.Id);
        Assert.Equal(used + 1, quota.Count);

        if (exchange == IntelExchange)
        {
            Assert.Equal(risk + Grant, player.IntelRisk.State.Value);
            Assert.Equal((int)risk + Grant, Assert.Single(changes.OfType<SCIntelRiskValueNtf>()).RiskValue);
            Assert.Equal(stamina, player.Progress.Stamina);
        }
        else
        {
            Assert.Equal(stamina + Grant, player.Progress.Stamina);
            Assert.Single(changes.OfType<SCPlayerAttrUpdateNtf>());
            Assert.Equal(risk, player.IntelRisk.State.Value);
        }
    }

    [Theory]
    [InlineData(IntelExchange, IntelLimitGroup, 10u, EnmTextCode.EnmTextCountGroupLimit)]
    [InlineData(CommonExchange, CommonLimitGroup, 6u, EnmTextCode.EnmTextCountGroupLimit)]
    [InlineData(IntelExchange, IntelLimitGroup, 0u, EnmTextCode.EnmTextIntelRiskExceedLimit)]
    [InlineData(CommonExchange, CommonLimitGroup, 0u, EnmTextCode.EnmTextStaminaRecoverMax)]
    public void RejectedPurchasesLeaveWalletMetersAndQuotaUnchanged(uint exchange, uint group, uint used, EnmTextCode error)
    {
        var player = NewPlayer();
        var stamina = player.Progress.StaminaMax - Grant + 1;
        var risk = fixture.Data.HouseDispatch.RiskLimit - Grant + 1;
        SetMeters(player, stamina, risk);
        player.Limits.Load([(group, used, Now)]);

        Assert.Equal((int)error, player.ExchangeStamina(exchange).Result);
        Assert.Equal(1_000L, player.Wallet.Balance(Currency));
        Assert.Equal(stamina, player.Progress.Stamina);
        Assert.Equal(risk, player.IntelRisk.State.Value);
        Assert.Equal(used, player.Limits.CountOf(group, Now));
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void InsufficientFundsAndUnknownExchangeLeaveQuotaUnused()
    {
        var player = NewPlayer(balance: 59);
        SetMeters(player, 0, 0);

        Assert.Equal((int)EnmTextCode.EnmTextMiniStaminaExchangeNotValid, player.ExchangeStamina(0).Result);
        Assert.Equal((int)EnmTextCode.EnmTextMoneyNotEnough, player.ExchangeStamina(CommonExchange).Result);
        Assert.Equal(59L, player.Wallet.Balance(Currency));
        Assert.Equal(0, player.Progress.Stamina);
        Assert.Equal(0u, player.Limits.CountOf(CommonLimitGroup, Now));
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void OnlineQuotaResetsNotifyAtTheDailyAndWeeklyBoundaries()
    {
        var sundayReset = new DateTimeOffset(2026, 12, 27, 4, 0, 0, TimeSpan.Zero);
        var mondayReset = sundayReset.AddDays(1);
        var beforeSundayReset = sundayReset.AddSeconds(-1);
        var player = NewPlayer();
        player.Limits.Load([(IntelLimitGroup, 10, beforeSundayReset), (CommonLimitGroup, 6, beforeSundayReset)]);

        Assert.Empty(player.AdvanceTime(beforeSundayReset).OfType<SCLimitGroupNtf>());
        var daily = Assert.Single(player.AdvanceTime(sundayReset).OfType<SCLimitGroupNtf>());
        Assert.Equal(0u, daily.Groups.Single(group => group.Id == CommonLimitGroup).Count);
        Assert.Equal(10u, daily.Groups.Single(group => group.Id == IntelLimitGroup).Count);
        Assert.Empty(player.AdvanceTime(mondayReset.AddSeconds(-1)).OfType<SCLimitGroupNtf>());

        var weekly = Assert.Single(player.AdvanceTime(mondayReset).OfType<SCLimitGroupNtf>());
        Assert.Equal(0u, weekly.Groups.Single(group => group.Id == IntelLimitGroup).Count);
        Assert.Empty(player.AdvanceTime(mondayReset).OfType<SCLimitGroupNtf>());
    }

    [Theory]
    [InlineData(CommonExchange, CommonLimitGroup, 6u, 27)]
    [InlineData(IntelExchange, IntelLimitGroup, 10u, 28)]
    public void FirstPurchaseAfterOfflineResetUsesTheStartingPrice(uint exchange, uint group, uint cap, int resetDay)
    {
        var reset = new DateTimeOffset(2026, 12, resetDay, 4, 0, 0, TimeSpan.Zero);
        var clock = new FixedTime { CurrentTime = reset.AddSeconds(-1) };
        var player = NewPlayer(clock: clock);
        player.Progress.Load(player.Progress.TeamLevel, player.Progress.TeamExp, player.Progress.Satiety, 0, clock.CurrentTime);
        player.IntelRisk.Load(new IntelRiskState(true, 0, clock.CurrentTime.ToUnixTimeSeconds()));
        player.Limits.Load([(group, cap, clock.CurrentTime)]);

        Assert.Equal((int)EnmTextCode.EnmTextCountGroupLimit, player.ExchangeStamina(exchange).Result);

        clock.CurrentTime = reset;
        Assert.Equal(0, player.ExchangeStamina(exchange).Result);
        Assert.Equal(940L, player.Wallet.Balance(Currency));
        Assert.Equal(1u, player.Limits.CountOf(group, reset));
    }

    private Player NewPlayer(long balance = 1_000, TimeProvider? clock = null)
    {
        var player = new Player(1, fixture.Data, clock ?? new FixedTime());
        player.Wallet.Load([(Currency, balance)]);
        return player;
    }

    private static void SetMeters(Player player, int stamina, uint risk)
    {
        player.Progress.Load(player.Progress.TeamLevel, player.Progress.TeamExp, player.Progress.Satiety, stamina, Now);
        player.IntelRisk.Load(new IntelRiskState(true, risk, Now.ToUnixTimeSeconds()));
    }

    private sealed class FixedTime : TimeProvider
    {
        public DateTimeOffset CurrentTime { get; set; } = Now;

        public override DateTimeOffset GetUtcNow() => CurrentTime;
    }
}
