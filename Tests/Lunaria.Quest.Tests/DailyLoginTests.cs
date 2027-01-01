using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class DailyLoginTests(QuestGameplayFixture fixture)
{
    private static readonly DateTimeOffset Start = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void StayingOnlineOverTheDayChangeCountsAsALogin()
    {
        var mission = Assert.Single(fixture.Data.DailyMissions.Missions, row => row.SubType == GlobalEventSub.PlayerLogin).Id;
        var clock = new Clock();
        var player = new Player(1, fixture.Data, clock);
        player.Account.Bind(1, "daily-login", "daily-login", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.CompleteRoleLogin();
        Assert.Equal(1u, Mission(player.DailyMissionData(), mission).Progress);
        Assert.Equal(1u, BattlePassLogin(player));
        player.ClaimDailyMissionPoints();
        player.DrainGameplayChanges();

        clock.Now = Start.AddDays(1);
        var messages = player.AdvanceTime(clock.Now);

        // The session sends the queued changes before the returned messages, so the last one is what the client keeps.
        var sent = player.DrainGameplayChanges().Concat(messages).OfType<SCDailyMissionNtf>().Last();
        var login = Mission(sent.Data, mission);
        Assert.Equal((1u, false), (login.Progress, login.IsClaimed));
        Assert.Equal(1u, BattlePassLogin(player));

        clock.Now = clock.Now.AddMinutes(1);
        Assert.Empty(player.AdvanceTime(clock.Now).Concat(player.DrainGameplayChanges()).OfType<SCDailyMissionNtf>());
    }

    private static DailyMissionItem Mission(DailyMissionData data, uint id) =>
        Assert.Single(data.MissionListData.MissionItems, row => row.MissionId == id);

    private uint BattlePassLogin(Player player)
    {
        var period = fixture.Data.BigMonthCards.Active(player.UtcNow)!.Row.Id;
        var task = Assert.Single(fixture.Data.BigMonthCards.Events(period), row => row.SubType == GlobalEventSub.PlayerLogin).Id;
        return player.BigMonthCards.State(period).Events.SingleOrDefault(row => row.Id == task)?.Progress ?? 0;
    }
}
