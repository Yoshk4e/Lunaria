using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class ActivityListTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void OptionalTasksAreAlwaysPresent()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new RoleRow(1, 1, 0, "", "", 0, false, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));

        var activities = player.ActivityData().ActivityList.ActivityInfos;

        Assert.Contains(activities, activity => activity.RecommendTask is { TaskId: 0, TaskType: 0 });
        Assert.All(activities, activity => {
            Assert.NotNull(activity.RecommendTask);
            Assert.NotNull(activity.EarlyRequiredTask);
        });
    }
}
