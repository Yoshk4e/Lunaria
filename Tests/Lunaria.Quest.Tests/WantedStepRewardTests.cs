using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>A run pays the reward row of its last finished step once, when it is settled.</summary>
[Collection("quest-gameplay")]
public sealed class WantedStepRewardTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const uint PassExperience = 31000001;
    private const uint MembershipPoints = 31000003;
    private const uint WeeklyCredit = 31000004;
    private const string QuestUnlockingWanted = "41002";

    private Player InRun(uint step, bool finished)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, [QuestUnlockingWanted], 1);
        Assert.Equal(0, player.EnterWanted(Entry));

        var run = player.Wanted.CaptureRun()!;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, step).First();
        player.Wanted.Load([], run with {
            Step = step,
            Current = run.Current with {
                ProcessId = process.Id,
                EventId = fixture.Data.WantedEventPools.Entries(process.Pool[0])[0].EventId,
                EventDone = finished,
                Status = finished ? EnmWantedStepStatus.EnmWssFinished : EnmWantedStepStatus.EnmWssStart,
                Awards = []
            }
        });
        Assert.Equal(step, player.Wanted.CurrentStep);
        return player;
    }

    private uint Points(Player player) =>
        player.Wanted.TalentData(fixture.Data.Wanted.Poster(fixture.Data.Wanted.Entry(Entry)!.WantedPosterId)!.TreeId).Points;

    [Fact]
    public void FinishingAStepPaysNoneOfItsRow()
    {
        var player = InRun(1, finished: false);

        var result = player.Wanted.OnBattleEnded(true);

        Assert.True(result.Completed);
        Assert.DoesNotContain(result.StepDrop, grant => grant.ItemId is PassExperience or MembershipPoints or WeeklyCredit);
    }

    [Theory]
    [InlineData(8, true, 8)]
    [InlineData(5, true, 5)]
    [InlineData(5, false, 4)]
    public void TheSettlementPaysTheRowOfTheLastFinishedStep(uint step, bool finished, uint paidStep)
    {
        var player = InRun(step, finished);
        var row = fixture.Data.Wanted.StepCount(Entry, paidStep)!.Award
            .Select(value => value.Split('=')).ToDictionary(pair => uint.Parse(pair[0]), pair => uint.Parse(pair[1]));
        var points = Points(player);

        var (result, settlement, _) = player.WantedOver();

        Assert.Equal(0, result);
        Assert.Equal(paidStep, settlement!.FinishStep);
        Assert.Equal(row, settlement.AwardCommon.ToDictionary(item => item.ItemId, item => item.ItemNum));
        Assert.Equal(row[WeeklyCredit], player.WantedCredit().WeeklyCredit);
        Assert.Equal(row[MembershipPoints], Points(player) - points);
        Assert.Equal(row[MembershipPoints], settlement.TalentPoint);
    }

    [Fact]
    public void ARunEndedFromOutsideReportsTheSameRewards()
    {
        var inside = InRun(5, finished: true);
        var outside = InRun(5, finished: true);
        outside.Wanted.Suspend(true);

        Assert.Equal(inside.WantedOver().Settlement, outside.WantedOver().Settlement);
    }

    [Fact]
    public void ARunWithoutAFinishedStepPaysNothing()
    {
        var player = InRun(1, finished: false);

        var settlement = player.WantedOver().Settlement!;

        Assert.Empty(settlement.AwardCommon);
        Assert.Equal(0u, player.WantedCredit().WeeklyCredit);
    }
}
