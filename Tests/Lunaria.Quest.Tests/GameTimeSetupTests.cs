using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class GameTimeSetupTests(QuestGameplayFixture fixture)
{
    private const uint EightInTheEvening = 20 * 60;
    private const uint SixInTheMorning = 6 * 60;
    private const uint Day = 24 * 60;

    private Player PlayerAt(uint minute)
    {
        var player = new Player(1, fixture.Data);
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        player.LoadGameTime(minute);
        return player;
    }

    [Theory]
    [InlineData(22 * 60, 22 * 60)]
    [InlineData(Day, 0)]
    [InlineData(Day + SixInTheMorning, SixInTheMorning)]
    public void TimeCanMoveToTheSameDayOrTheNextOne(uint requested, uint expected)
    {
        var player = PlayerAt(EightInTheEvening);

        var reply = player.SetupGameTime(new CSGameTimeSetupReq { SlipToTime = requested });

        Assert.Equal(0, reply.Result);
        Assert.Equal(expected, reply.SlipToTime);
        Assert.Equal(expected, player.GameTimeMinutes);
    }

    [Fact]
    public void TimeBeyondTheNextDayIsRejected()
    {
        var player = PlayerAt(EightInTheEvening);

        Assert.NotEqual(0, player.SetupGameTime(new CSGameTimeSetupReq { SlipToTime = 2 * Day }).Result);
        Assert.Equal(EightInTheEvening, player.GameTimeMinutes);
    }

    [Fact]
    public void QuestWaitingForTheNextMorningAdvances()
    {
        const uint quest = 11020;
        const ulong waitForMorning = 11020054;
        var player = PlayerAt(EightInTheEvening);
        player.Tasks.Load([(1u, quest, waitForMorning, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        player.SetupGameTime(new CSGameTimeSetupReq { SlipToTime = Day + SixInTheMorning });

        Assert.Contains(player.SettleServerTargets(), outcome => outcome.Progress.PassedSteps.Contains(waitForMorning));
    }
}
