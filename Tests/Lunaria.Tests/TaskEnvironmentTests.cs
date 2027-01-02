using System.Globalization;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class TaskEnvironmentTests(BundledGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;

    private void AtActions(Player player, params ulong[] actions) => player.Tasks.Load(actions.Select(action => {
        var step = Assets.Tasks.StepOfAction(TaskAssets.QuestMain, action);
        return (TaskAssets.QuestMain, Assets.Tasks.TaskOfStep(TaskAssets.QuestMain, step), step,
            Array.Empty<(ulong, uint, uint)>().AsEnumerable());
    }), []);

    [Fact]
    public void EveryReachableTimeSetting_AppliesAfterCompletionAndUsesClientMinutesAndWeather()
    {
        var count = 0;
        foreach (var row in fixture.Rows("P_TaskSteps_QuestMain"))
        {
            if (!row.TryGetProperty("pushGameTime", out var push)) continue;
            var step = row.GetProperty("id").GetUInt64();
            var task = Assets.Tasks.TaskOfStep(TaskAssets.QuestMain, step);
            if (task == 0) continue;
            var actions = Assets.Tasks.Actions(TaskAssets.QuestMain, step);
            var requiredActions = actions.Where(id => Assets.Tasks.IsNecessary(TaskAssets.QuestMain, id)).ToArray();
            var actionId = requiredActions.Last();
            var action = Assets.Tasks.Action(TaskAssets.QuestMain, actionId)!;
            var player = new Player(1, Assets);
            AtActions(player, actionId);
            Assert.Equal(0, player.Tasks.SetActivation(TaskAssets.QuestMain, task, true));
            player.LoadGameTime(23 * 60);
            player.LoadWeather((uint)WeatherType.Rainy);
            var query = player.ReportTaskAction(TaskAssets.QuestMain, actionId, 0);
            Assert.Empty(query.Outcome!.AllNotifications);
            Assert.Equal(23 * 60u, player.GameTimeMinutes);
            Assert.Equal(WeatherType.Rainy, player.CurrentWeather);
            switch ((ServerTarget)action.ServerTargetType)
            {
                case ServerTarget.CompleteCaseStage:
                    var stage = Assets.Cases.Stage(ulong.Parse(action.ServerParam1))!;
                    player.Cases.Load([new() { CaseId = stage.CaseId, Path = [checked((uint)stage.Id)] }]);
                    break;
                case ServerTarget.EnterMap:
                case ServerTarget.ArriveMap:
                    TargetParameter.TryId(action.ServerParam1, out var map);
                    Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
                    Assert.Equal(0, player.Map.FinishEnter());
                    break;
                case ServerTarget.SetSavepoint:
                    Assert.Equal(0, player.Map.BeginEnter(100001001001, 0).Code);
                    Assert.Equal(0, player.Map.FinishEnter());
                    break;
                case ServerTarget.CompleteTask:
                    TargetParameter.TryCount(action.ServerParam1, out var required);
                    player.Tasks.Load([(TaskAssets.QuestMain, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())],
                        [(TaskAssets.QuestMain, required)]);
                    break;
                case ServerTarget.ReachGameTime:
                    TargetParameter.TryCount(action.ServerParam1, out var minute);
                    player.LoadGameTime(minute);
                    break;
            }
            foreach (var prior in requiredActions.SkipLast(1))
            {
                var prerequisite = Assets.Tasks.Action(TaskAssets.QuestMain, prior)!;
                if (prerequisite.ServerTargetType == (int)ServerTarget.EnterMap)
                {
                    Assert.Equal(0, player.Map.BeginEnter(ulong.Parse(prerequisite.ServerParam1), 0).Code);
                    Assert.Equal(0, player.Map.FinishEnter());
                }
                Assert.Equal(0, player.ReportTaskAction(TaskAssets.QuestMain, prior, 1).Code);
            }
            var before = player.GameTimeMinutes;
            var result = player.ReportTaskAction(TaskAssets.QuestMain, actionId, 1);
            Assert.Equal(0, result.Code);
            Assert.True(result.Outcome!.Progress.StepAdvanced, $"Step {step} did not complete");
            Assert.Contains(step, result.Outcome.Progress.PassedSteps);
            var parts = push[1].GetString()!.Split(':');
            var minutes = (uint)(decimal.Parse(parts[0], CultureInfo.InvariantCulture) * 60)
                + (parts.Length == 2 ? uint.Parse(parts[1], CultureInfo.InvariantCulture) : 0);
            var expectedMinute = (push[0].GetString() == "1" ? before + minutes : minutes) % 1440;
            var expectedWeather = row.TryGetProperty("setGameWeather", out var weather)
                ? (WeatherType)weather.GetUInt32() : WeatherType.Rainy;
            Assert.Equal(expectedMinute, player.GameTimeMinutes);
            Assert.Equal(expectedWeather, player.CurrentWeather);
            var slips = result.Outcome.AllNotifications.OfType<SCGameTimeSlipNtf>().ToArray();
            if (expectedMinute != before || expectedWeather != WeatherType.Rainy)
            {
                var slip = Assert.Single(slips);
                Assert.Equal(expectedMinute, slip.SlipToTime);
                Assert.Equal((uint)expectedWeather, slip.CurWeather);
                Assert.Equal(player.GameTimeMinutes, slip.SlipToTime);
            }
            else Assert.Empty(slips);
            Assert.Empty(player.ReportTaskAction(TaskAssets.QuestMain, actionId, 1).Outcome!.AllNotifications);
            count++;
        }
        Assert.Equal(95, count);
    }

    [Fact]
    public void WeatherOnlyStep_ChangesWeatherWithoutMovingTheClock()
    {
        var player = new Player(1, Assets);
        AtActions(player, 110010000);
        player.LoadGameTime(330);
        player.LoadWeather((uint)WeatherType.Foggy);
        var outcome = player.ReportTaskAction(TaskAssets.QuestMain, 110010000, 1).Outcome!;
        var slip = Assert.Single(outcome.AllNotifications.OfType<SCGameTimeSlipNtf>());
        Assert.Equal(330u, slip.SlipToTime);
        Assert.Equal(330u, player.GameTimeMinutes);
        Assert.Equal((uint)WeatherType.AfterRain, slip.CurWeather);
        Assert.Equal(WeatherType.AfterRain, player.CurrentWeather);
    }

    [Fact]
    public void FailedStepAndCleanup_DoNotApplySuccessfulCompletionEnvironment()
    {
        var player = new Player(1, Assets);
        AtActions(player, 110030400);
        player.LoadGameTime(330);
        player.LoadWeather((uint)WeatherType.Foggy);
        Assert.Empty(player.ReportTaskAction(TaskAssets.QuestMain, 110030420, 1).Outcome!.AllNotifications);
        var failure = player.ReportTaskAction(TaskAssets.QuestMain, 110030450, 1).Outcome!;
        Assert.True(failure.Progress.TaskFailed);
        Assert.Empty(failure.AllNotifications.OfType<SCGameTimeSlipNtf>());
        Assert.Equal(330u, player.GameTimeMinutes);
        Assert.Equal(WeatherType.Foggy, player.CurrentWeather);
    }

    [Fact]
    public void MapArrivalPolling_AppliesEnvironmentAndCrossesAnotherActiveTimeTarget()
    {
        var player = new Player(1, Assets);
        AtActions(player, 110012101, 3111600500);
        player.LoadGameTime(23 * 60);
        player.LoadWeather((uint)WeatherType.Foggy);
        player.Map.BeginEnter(100001001001, 0);
        player.Map.FinishEnter();
        var outcomes = player.SettleServerTargets();
        var arrivalIndex = outcomes.ToList().FindIndex(o => o.Progress.TaskId == 11001);
        var timeIndex = outcomes.ToList().FindIndex(o => o.Progress.SettledActions.Any(a => a.ActionId == 3111600500));
        Assert.True(arrivalIndex >= 0 && timeIndex > arrivalIndex);
        var slip = Assert.Single(outcomes.SelectMany(o => o.AllNotifications).OfType<SCGameTimeSlipNtf>());
        Assert.Equal(1020u, slip.SlipToTime);
        Assert.Equal(1020u, player.GameTimeMinutes);
        Assert.Equal((uint)WeatherType.AfterRain, slip.CurWeather);
        Assert.Empty(player.SettleServerTargets());
    }

    [Fact]
    public void SameTimeAndWeather_DoNotAddADayOrRepeatTheSlip()
    {
        var player = new Player(1, Assets);
        AtActions(player, 110030400);
        player.LoadGameTime(720);
        player.LoadWeather((uint)WeatherType.Sunny);
        var result = player.ReportTaskAction(TaskAssets.QuestMain, 110030400, 1);
        Assert.True(result.Outcome!.Progress.StepAdvanced);
        Assert.Empty(result.Outcome.AllNotifications.OfType<SCGameTimeSlipNtf>());
        Assert.Equal(720u, player.GameTimeMinutes);
    }

    [Fact]
    public void SeekingPastClientSteps_AppliesTheirEnvironmentInOrder()
    {
        var player = new Player(1, Assets);
        AtActions(player, 110030200);
        player.LoadGameTime(600);
        player.LoadWeather((uint)WeatherType.Foggy);
        var result = player.ReportTaskAction(TaskAssets.QuestMain, 110030400, 1).Outcome!;
        Assert.Equal(new ulong[] { 1100302, 1100304 }, result.Progress.PassedSteps);
        var slips = result.AllNotifications.OfType<SCGameTimeSlipNtf>().ToArray();
        Assert.Equal([600u, 720u], slips.Select(slip => slip.SlipToTime));
        Assert.Equal(720u, player.GameTimeMinutes);
        Assert.All(slips, slip => Assert.Equal((uint)WeatherType.Sunny, slip.CurWeather));
    }

    [Fact]
    public void InvalidWeather_RejectsTheWholeTimeRequestWithoutChangingState()
    {
        var player = new Player(1, Assets);
        player.LoadGameTime(600);
        player.LoadWeather((uint)WeatherType.Foggy);
        player.ClearSaveDirty();
        Assert.NotEqual(0, player.SetupGameTime(new() { SlipToTime = 300, Weather = uint.MaxValue }).Result);
        Assert.Equal(600u, player.GameTimeMinutes);
        Assert.Equal(WeatherType.Foggy, player.CurrentWeather);
        Assert.False(player.SaveDirty);
    }

    private sealed class FixedWeatherRoll(long value) : Random
    {
        public override long NextInt64(long maxValue)
        {
            Assert.InRange(value, 0, maxValue - 1);
            return value;
        }
    }

    [Theory]
    [InlineData(0, 40, WeatherType.Sunny, WeatherType.Rainy)]
    [InlineData(300, 70, WeatherType.Rainy, WeatherType.AfterRain)]
    [InlineData(540, 90, WeatherType.AfterRain, WeatherType.Foggy)]
    [InlineData(1020, 50, WeatherType.Sunny, WeatherType.AfterRain)]
    [InlineData(1140, 70, WeatherType.Rainy, WeatherType.AfterRain)]
    [InlineData(1320, 40, WeatherType.Sunny, WeatherType.Rainy)]
    public void RandomWeather_UsesTheTableWeightsAtEachPeriodBoundary(uint minute, long threshold, WeatherType previous, WeatherType next)
    {
        foreach (var (roll, expected) in new[] { (threshold - 1, previous), (threshold, next) })
        {
            var player = new Player(1, Assets, random: new Game.Player.Gameplay.GameplayRandom(weather: new FixedWeatherRoll(roll)));
            var reply = player.SetupGameTime(new() { SlipToTime = minute });
            Assert.Equal(0, reply.Result);
            Assert.Equal((uint)expected, reply.Weather);
            Assert.Equal(expected, player.CurrentWeather);
            Assert.Equal(minute, player.GameTimeMinutes);
        }
    }

    [Theory]
    [InlineData("3", "17")]
    [InlineData("2", "25")]
    [InlineData("2", "-1")]
    [InlineData("2", "NaN")]
    public void UnsupportedTimeSettings_FailResourceValidation(string mode, string value) =>
        Assert.Throws<ResourceException>(() => WorldTimeRules.ParseStep(new PTaskStepsQuestMain {
            Id = 1, PushGameTime = [mode, value]
        }));
}
