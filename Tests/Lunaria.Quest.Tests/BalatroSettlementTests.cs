using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BalatroSettlementTests(QuestGameplayFixture fixture)
{
    private const uint LevelWithoutNightmare = 101;
    private const uint LevelWithNightmare = 104;

    [Fact]
    public void ClearingALevelOffersEveryRepeatedReward()
    {
        var player = Start(LevelWithoutNightmare);
        while (Status(player) == EnmBalatroRunStatus.BalatroRunStatusPlaying) FinishRound(player, true);

        Assert.Equal(EnmBalatroRunStatus.BalatroRunStatusWin, Status(player));
        Assert.Equal(6u, player.Balatro.Run!.RoundIndex);
        Assert.Equal(4u, ClientOffer(player));

        player.IntelRiskData();
        var before = player.IntelRisk.State.Value;
        var reply = player.SettleBalatro(new() { RepeatedClaimCount = ClientOffer(player) });

        Assert.Equal(0, reply.Result);
        Assert.Equal(4 * fixture.Data.Balatro.ReplayRiskCost, before - player.IntelRisk.State.Value);
    }

    [Fact]
    public void TheNightmareGatewayStaysOnTheLastNormalRound()
    {
        var player = Start(LevelWithNightmare);
        var start = fixture.Data.Balatro.Level(LevelWithNightmare)!.HellStartRoundIndex;
        ReachGateway(player);

        Assert.Equal(start - 1, player.Balatro.Run!.RoundIndex);
        Assert.Empty(player.Balatro.Run!.ShopItems);

        Assert.Equal(0, player.ContinueBalatroHell().Result);
        Assert.Equal(EnmBalatroRunStatus.BalatroRunStatusPlaying, Status(player));
        Assert.Equal(start, player.Balatro.Run!.RoundIndex);
        Assert.True(player.Balatro.Run!.IsFirstPlay);
        Assert.NotEmpty(player.Balatro.Run!.ShopItems);
        Assert.Equal(player.Balatro.ReplayLimit, ClientOffer(player));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LosingInTheNightmareOffersTheRewardsOfTheLastRoundWon(int nightmareWins)
    {
        var player = Start(LevelWithNightmare);
        ReachGateway(player);
        Assert.Equal(0, player.ContinueBalatroHell().Result);
        for (var win = 0; win < nightmareWins; win++) FinishRound(player, true);
        FinishRound(player, false);

        Assert.Equal(EnmBalatroRunStatus.BalatroRunStatusWin, Status(player));
        Assert.Equal(0, player.SettleBalatro(new() { RepeatedClaimCount = ClientOffer(player) }).Result);
    }

    [Fact]
    public void LosingANormalRoundOffersTheRewardsOfThePreviousRound()
    {
        var player = Start(LevelWithoutNightmare);
        for (var win = 0; win < 4; win++) FinishRound(player, true);
        FinishRound(player, false);

        Assert.Equal(EnmBalatroRunStatus.BalatroRunStatusLose, Status(player));
        Assert.Equal(5u, player.Balatro.Run!.RoundIndex);
        Assert.Equal(2u, ClientOffer(player));
    }

    [Fact]
    public void SavesThatPointPastTheRoundWonAreCorrected()
    {
        var player = Start(LevelWithNightmare);
        ReachGateway(player);
        var save = player.Balatro.Save;
        var completed = save.Run!.RoundIndex;

        foreach (var round in new[] { completed, completed + 1 })
        {
            var restored = new Player(1, fixture.Data);
            restored.Balatro.Load(save with { Run = save.Run with { RoundIndex = round } });

            Assert.Equal(completed, restored.Balatro.Run!.RoundIndex);
            Assert.Equal(restored.Balatro.ReplayLimit, ClientOffer(restored));
            Assert.Equal(0, restored.ContinueBalatroHell().Result);
            Assert.Equal(completed + 1, restored.Balatro.Run!.RoundIndex);
        }
    }

    private Player Start(uint level)
    {
        var player = new Player(1, fixture.Data);
        player.Balatro.Start(level, 1, 1);
        return player;
    }

    private void ReachGateway(Player player)
    {
        while (Status(player) == EnmBalatroRunStatus.BalatroRunStatusPlaying) FinishRound(player, true);
        Assert.Equal(EnmBalatroRunStatus.BalatroRunStatusHellGateway, Status(player));
        Assert.Equal(player.Balatro.ReplayLimit, ClientOffer(player));
    }

    private void FinishRound(Player player, bool win)
    {
        var run = player.Balatro.Run!;
        var goal = fixture.Data.Balatro.Round(run.LevelId, run.RoundIndex)!.GoalPoint;
        Assert.Equal(0, player.StartBalatroBlind(ByteString.Empty).Result);
        Assert.Equal(0, player.FinishBalatroBlind(new() { IsWin = win, Score = win ? goal : 0 }).Result);
        Assert.Equal(player.Balatro.ReplayLimit, ClientOffer(player));
    }

    /// <summary>SM_Common_BalatroCommon:ShowSettlementUI: a won run stands on the round it completed, any other run on the next one.</summary>
    private uint ClientOffer(Player player)
    {
        var run = player.Balatro.Run!;
        var completed = Status(player) is EnmBalatroRunStatus.BalatroRunStatusWin or EnmBalatroRunStatus.BalatroRunStatusHellGateway ?
            run.RoundIndex :
            run.RoundIndex - 1;
        return fixture.Data.Balatro.Round(run.LevelId, completed)?.RepeatedDropNum ?? 0;
    }

    private static EnmBalatroRunStatus Status(Player player) => (EnmBalatroRunStatus)player.Balatro.Run!.RunStatus;
}
