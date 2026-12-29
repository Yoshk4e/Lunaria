using Lunaria.Game.Player;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WarrantObjectiveTests(QuestGameplayFixture fixture)
{
    private const uint DailyOunces = 20003;
    private const uint WeeklyStocks = 20006;
    private const uint WeeklyUnmaskings = 20007;
    private const uint WeeklyVitality = 20011;
    private const uint PeriodOunceSpending = 20013;
    private const uint PeriodCoffeeClears = 20016;
    private const uint PeriodThoughtExperimentLayer = 20019;
    private const uint EndOfIntoDarkness = 11026;
    private const string PropertyAndIntelIntro = "1100304";

    [Fact]
    public void StockObjectiveCountsSuccessfulClaimsOnceEvenWhenSeveralHousesPay()
    {
        var clock = new SeasonClock();
        var player = new Player(1, fixture.Data, clock);
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, [PropertyAndIntelIntro], 1);
        var anchor = clock.Now.ToUnixTimeSeconds();
        var houses = fixture.Data.Houses.All.Take(2)
            .Select(row => new HouseState(row.Id, EnmHouseState.Open, 1, anchor, 0) { IncomePerMinute = 60 });
        player.Houses.Load(houses, player.Houses.System with { LastClaimTime = anchor });
        var cooldown = TimeSpan.FromSeconds(fixture.Data.Houses.IncomeClaimCooldown);
        clock.Now += cooldown;

        Assert.Equal(0, player.ClaimHouseIncome().Code);
        Assert.Equal(1u, Objective(player, WeeklyStocks));
        Assert.NotEqual(0, player.ClaimHouseIncome().Code);
        Assert.Equal(1u, Objective(player, WeeklyStocks));

        for (var claim = 0; claim < 2; claim++)
        {
            clock.Now += cooldown;
            Assert.Equal(0, player.ClaimHouseIncome().Code);
        }

        Assert.Equal(3u, Objective(player, WeeklyStocks));
        Assert.Equal(0, player.ClaimBigMonthCardEvents(WeeklyStocks, all: false).Result);
    }

    [Fact]
    public void VitalityFeedsBothTheDailyAndFilteredWeeklyObjectives()
    {
        const uint dailyVitality = 20002;
        var player = new Player(1, fixture.Data, new SeasonClock());

        new ProgressionHooks().Handle(player, new StaminaSpent(30), new PlayerChanges());

        Assert.Equal(1u, Objective(player, dailyVitality));
        Assert.Equal(30u, Objective(player, WeeklyVitality));
    }

    [Fact]
    public void OunceObjectivesUseEarnedCurrencyAndSuccessfulDebitsInTheActiveSeason()
    {
        const uint experienceBook = 11201003;
        var player = new Player(1, fixture.Data, new SeasonClock());
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, [PropertyAndIntelIntro], 1);
        player.Wallet.Load([]);
        var character = player.Characters.All[0].InstId;
        player.Bag.Add(experienceBook, 1);
        var books = new ItemGrant[] { new(experienceBook, 1) };
        var item = fixture.Data.Items.CurrencyItemFor((int)MoneyType.Coins)!.Value;

        player.GlobalEvents.SetAtLeast(GlobalEventSub.CurrencyCost, ["1"], 100_000);
        Assert.Equal(0u, Objective(player, PeriodOunceSpending));
        Assert.NotEqual(0, player.LevelUpCharacter(character, books).Code);
        Assert.Equal(0u, Objective(player, PeriodOunceSpending));

        player.GrantRewards([new(item, 5_000)], EnmItemReason.EnmItemChangeNormal);
        Assert.Equal(2_000u, Objective(player, DailyOunces));
        Assert.Equal(0, player.LevelUpCharacter(character, books).Code);
        Assert.Equal(checked((uint)(5_000 - player.Wallet.Coin)), Objective(player, PeriodOunceSpending));
    }

    [Fact]
    public void CoffeehouseCountsRepeatClearsAndIgnoresFailedOrDuplicateFinishes()
    {
        var player = new Player(1, fixture.Data, new SeasonClock());
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, [PropertyAndIntelIntro], 1);
        var stage = fixture.Data.Coffee.Stages.Single(row => row.CoffeeGameMode == CoffeeGameMode.Normal && row.NeedCount == 0);
        var finish = new CSReqCoffeeFinishStage { StageId = stage.Id };
        Assert.Equal(0, player.StartCoffee(stage.Id).Result);
        Assert.Equal(0, player.FinishCoffee(finish).Result);
        Assert.Equal(0u, Objective(player, PeriodCoffeeClears));

        finish.TotalScore = stage.Condition1Value;
        finish.IndexStar.Add((uint)CoffeeStar.Score);
        for (var clear = 0; clear < 2; clear++)
        {
            Assert.Equal(0, player.StartCoffee(stage.Id).Result);
            Assert.Equal(0, player.FinishCoffee(finish).Result);
            Assert.NotEqual(0, player.FinishCoffee(finish).Result);
        }

        Assert.Equal(2u, Objective(player, PeriodCoffeeClears));
    }

    [Fact]
    public void ThoughtExperimentObjectiveRequiresTheConfiguredLayer()
    {
        const uint ongoingProject = 1000;
        var player = new Player(1, fixture.Data, new SeasonClock());
        player.Tasks.Load([], [(TaskAssets.QuestMain, EndOfIntoDarkness)]);

        FinishLayer(5);
        Assert.Equal(0u, Objective(player, PeriodThoughtExperimentLayer));
        FinishLayer(6);
        Assert.Contains(player.BigMonthCards.State(2).Events, row => row.Id == PeriodThoughtExperimentLayer && row.Progress == 1);
        Assert.Equal(1u, Objective(player, PeriodThoughtExperimentLayer));

        void FinishLayer(uint layerIndex)
        {
            var layer = fixture.Data.Abyss.Layer(ongoingProject, layerIndex)!;
            var rooms = layer.RoomId.Select((id, index) => new AbyssRoomClear((uint)index + 1, id, 1_000)).ToArray();
            player.Abyss.Load(player.Abyss.Save with {
                Active = new AbyssRun(ongoingProject, layerIndex, (uint)rooms.Length, PlayId: 1) { Completed = rooms }
            });
            var result = player.FinishAbyss(new CSReqAbyssFinish {
                AbyssId = ongoingProject, IsWin = true, FinishReason = EnmAbyssFinishReason.Normal
            });
            Assert.Equal(0, result.Result);
        }
    }

    [Fact]
    public void ObjectivesOfLockedFeaturesAreListedOnceTheyUnlock()
    {
        var player = new Player(1, fixture.Data, new SeasonClock());
        var unmasked = new BattleCompleted(0, EBattleType.EnmBattleTypeExpose, []);

        new ProgressionHooks().Handle(player, unmasked, new PlayerChanges());
        Assert.DoesNotContain(player.BigMonthCardData().Data.Events, row => row.Cfg.Id == WeeklyUnmaskings);
        Assert.Contains(player.BigMonthCardData().Data.Events, row => row.Cfg.Id == WeeklyVitality);

        player.Tasks.Load([], [(TaskAssets.QuestMain, EndOfIntoDarkness)]);
        Assert.Equal(0u, Objective(player, WeeklyUnmaskings));
        new ProgressionHooks().Handle(player, unmasked, new PlayerChanges());
        Assert.Equal(1u, Objective(player, WeeklyUnmaskings));
    }

    private static uint Objective(Player player, uint id)
    {
        var reply = player.BigMonthCardData();
        Assert.Equal(0, reply.Result);
        return reply.Data.Events.Single(row => row.Cfg.Id == id).Progress;
    }

    private sealed class SeasonClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
