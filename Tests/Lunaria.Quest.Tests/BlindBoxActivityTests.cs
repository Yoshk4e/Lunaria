using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BlindBoxActivityTests(QuestGameplayFixture fixture)
{
    private const uint Activity = 1020;
    private const string UnlockStep = "11009005";

    private Player Role()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, [UnlockStep], 1);
        return player;
    }

    private static EnmActivityState State(ActivityList list) => list.ActivityInfos.Single(row => row.ActivityId == Activity).State;

    [Fact]
    public void TheLastDrawCompletesTheActivity()
    {
        var player = Role();
        var config = fixture.Data.BlindBoxes.Activity(Activity)!;
        var cost = checked((uint)config.CoinCosts.Sum(count => (long)count));
        player.GrantRewards([new ItemGrant(fixture.Data.BlindBoxes.Token, cost)], EnmItemReason.EnmItemChangeGm);
        Assert.Equal(EnmActivityState.Running, State(player.ActivityData().ActivityList));

        for (var draw = 1; draw < config.PullCount; draw++) Assert.Equal(0, player.DrawBlindBox(Activity).Result);
        Assert.Equal(EnmActivityState.Running, State(player.ActivityData().ActivityList));
        player.DrainGameplayChanges();

        Assert.Equal(0, player.DrawBlindBox(Activity).Result);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCActivityListNtf>());
        Assert.Equal(EnmActivityState.Completed, State(update.ActivityList));
        Assert.Equal((int)EnmTextCode.EnmTextBlindboxPoolEmpty, player.DrawBlindBox(Activity).Result);
    }

    [Fact]
    public void AnEmptiedPoolStaysCompletedAndReadableAfterLoading()
    {
        var player = Role();
        var pool = fixture.Data.BlindBoxes.Pool(Activity);
        player.BlindBoxes.Load(new() {
            Activities = [new(Activity, pool.Select(prize => new Game.Player.Managers.BlindBoxDraw(prize.Id, 1)).ToArray())]
        });

        Assert.Equal(EnmActivityState.Completed, State(player.ActivityData().ActivityList));
        var data = player.BlindBoxData(Activity);
        Assert.Equal(0, data.Result);
        Assert.Equal(pool.Count, data.Info.DrawRecords.Count);
    }
}
