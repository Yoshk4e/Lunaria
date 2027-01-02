using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class WantedDefinitionTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void ServerDefinitions_LoadWithClientEnumAndAllFourParameters()
    {
        Assert.Equal(23, fixture.Data.Wanted.Awards.Count);
        var definition = fixture.Data.Wanted.Award(122)!;
        Assert.Equal(50u, definition.Probability);
        Assert.Equal(EWantedAwardType.AddBlessSelect, definition.Behavior);
        Assert.Equal(new uint[] { 2, 3, 4 }, definition.Rule.Qualities);
        Assert.Equal(1, fixture.Data.Wanted.Award(204)!.Rule.MinCount);
        Assert.Equal(2, fixture.Data.Wanted.Award(204)!.Rule.MaxCount);
        Assert.Equal(new uint[] { 10001, 10002, 10004 }, fixture.Data.Wanted.Award(201)!.Rule.Candidates.Take(3));
    }

    [Fact]
    public void Blesses_AreOnlyThoseTheClientCanShow()
    {
        // CBT1 server data also lists blesses 1000001-1000003, but the CBT1 client P_WantedPosterBlessTable does not:
        // its settlement screen (SortBless) fails on them and the player is left frozen after the run.
        Assert.DoesNotContain(fixture.Data.Wanted.AllBlesses, b => b.Id is >= 1000001 and <= 1000003);
    }

    [Fact]
    public void PercentageRoll_ControlsOnlyTheOptionalAward()
    {
        var hit = At(10102, 1, 1101, new ControlledRandom(0));
        Assert.True(hit.OnBattleEnded(true).Completed);
        Assert.Equal([101u, 121u], hit.CaptureRun()!.Current.Awards.Select(a => a.AwardId));
        Assert.Equal(100u, hit.CoinsCurrent);

        var miss = At(10102, 1, 1101, new ControlledRandom(99));
        Assert.True(miss.OnBattleEnded(true).Completed);
        Assert.Equal(101u, Assert.Single(miss.CaptureRun()!.Current.Awards).AwardId);
        Assert.Equal(100u, miss.CoinsCurrent);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void RandomAwards_GrantConfiguredCounts_AndUseConfiguredCurrencyAmounts(bool maximum, int expected)
    {
        var manager = At(10101, 5, 16, new ControlledRandom(0, maximum));
        Assert.True(manager.OnBattleEnded(true).Completed);
        Assert.Equal(expected, manager.ToResource().BlessIds.Count);
        Assert.Single(manager.ToResource().RelicsIds);
        Assert.Equal(5u, manager.CurrentStep);
        var ordinary = At(10101, 1, 11, new ControlledRandom(0));
        Assert.True(ordinary.OnBattleEnded(true).Completed);
        Assert.Equal(100u, ordinary.CoinsCurrent);
    }

    [Fact]
    public void ChoicesAndRedemption_SurviveSave_WithoutRerollOrRepeatPayment()
    {
        var player = new Player(1, fixture.Data);
        var manager = At(10102, 5, 1139, new ControlledRandom(0));
        Assert.True(manager.OnBattleEnded(true).Completed);
        player.Wanted.Load([], manager.CaptureRun());
        player.Progress.Load(1, 0, 0, 200, DateTimeOffset.UtcNow);
        Assert.Equal(0, player.WantedStaminaExchange(10102, 1).Result);
        var stamina = player.Progress.Stamina;
        var snapshot = RoleSaveMapper.Capture(player);
        var reloaded = new Player(2, fixture.Data);
        RoleSaveMapper.Apply(reloaded, snapshot);
        Assert.Equal(player.Wanted.ToStepNotification(), reloaded.Wanted.ToStepNotification());
        Assert.NotEqual(0, reloaded.WantedStaminaExchange(10102, 1).Result);
        Assert.Equal(stamina, reloaded.Progress.Stamina);
    }

    [Fact]
    public void SellingCreature_PaysSchemaRecyclingPriceOnce()
    {
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        // CBT1 prices every creature at 0: selling pays the table price, once.
        var creature = fixture.Data.Wanted.AllCreatures.MaxBy(c => c.Price)!;
        player.Wanted.Load([], player.Wanted.CaptureRun()! with { Bionics = [new WantedBionics(creature.Id, 7)] });
        var balance = player.Wanted.CoinsCurrent;
        Assert.Equal(0, player.GiveUpWantedBionics(7));
        Assert.Equal(balance + creature.Price, player.Wanted.CoinsCurrent);
        Assert.NotEqual(0, player.GiveUpWantedBionics(7));
        Assert.Equal(balance + creature.Price, player.Wanted.CoinsCurrent);
    }

    private WantedManager At(uint entry, uint step, uint room, Random random)
    {
        var manager = new WantedManager(fixture.Data, new(), random);
        manager.Enter(entry, []);
        WantedScenario.AtRoom(fixture.Data, manager, step, room);
        return manager;
    }

    [Fact]
    public void BossCompletion_OffersTheSettlementNpcOnce()
    {
        var manager = At(10101, 8, 19, new ControlledRandom(0));
        Assert.DoesNotContain(manager.Npcs(), n => n.Id == 1301);
        Assert.True(manager.OnBattleEnded(true).Completed);
        Assert.False(manager.OnBattleEnded(true).Completed);
        var npc = Assert.Single(manager.Npcs());
        Assert.Equal(1301u, npc.Id);
        Assert.Equal((uint)WantedNpcType.Settlement, fixture.Data.Wanted.Npc(npc.Id)!.NpcType);
        Assert.True(manager.Over().Settlement.Victory);
        Assert.NotEqual(0, manager.Over().Result);
    }

    private sealed class ControlledRandom(int percentage, bool maximum = false) : Random
    {
        public override int Next(int maxValue) => maxValue == 100 ? percentage : 0;
        public override int Next(int minValue, int maxValue) => maximum ? maxValue - 1 : minValue;
        public override long NextInt64(long maxValue) => 0;
    }
}
