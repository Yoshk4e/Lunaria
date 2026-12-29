using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RegionalAchievementTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(20101u)]
    [InlineData(20301u)]
    [InlineData(20401u)]
    [InlineData(20501u)]
    public void UnlockingListedTeleportsCompletesGoal(uint achievementId)
    {
        var player = ActivePlayer();
        var goal = fixture.Data.Achievements.Get(achievementId)!;
        var points = UnlockAssets.NumericArgs(goal.Args);

        foreach (var point in points.SkipLast(1))
            Assert.Equal(0, player.UnlockTeleport(point));

        Assert.Equal(goal.NeedCount - 1, Progress(player, achievementId));
        Assert.Equal(0, player.UnlockTeleport(points[^1]));
        var completed = Assert.Single(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            message => message.AchievementId == achievementId);
        Assert.Equal(goal.NeedCount, completed.Progress);

        var claim = player.ClaimAchievementRewards([achievementId], []);
        Assert.Equal(0, claim.Response.Result);
    }

    [Theory]
    [InlineData(20204u, 102000ul, 100021ul, 40000ul)]
    [InlineData(20304u, 101003ul, 100021ul, 40077ul)]
    [InlineData(20402u, 100021ul, 101003ul, 40082ul)]
    public void ChestGoalUsesRegionalCollectionHistory(uint achievementId, ulong chestId, ulong otherRegion, ulong otherTemplate)
    {
        var player = ActivePlayer();
        var goal = fixture.Data.Achievements.Get(achievementId)!;
        var chest = fixture.Data.Collections.WorldObject(chestId)!;
        var collected = UnlockAssets.NumericArgs(goal.Args.Skip(1)).SelectMany(fixture.Data.Collections.WorldObjects)
            .Where(row => row.Id != chestId && row.TemplateId == chest.TemplateId)
            .Select(row => row.Id).Take((int)goal.NeedCount - 1).ToArray();
        player.Collections.LoadCollectedInstances([.. collected, collected[0], otherRegion, otherTemplate]);

        Assert.Equal(goal.NeedCount - 1, Progress(player, achievementId));

        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.Map.Load(chest.BlockId, 0, [], [], ((int)chest.PosX, (int)chest.PosY, (int)chest.PosZ));
        var result = player.Collect(chestId, ENU_COLLECTION_OP.EnCollectionOpCollect, DateTimeOffset.UtcNow);

        Assert.Equal(0, result.Code);
        var completed = Assert.Single(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            message => message.AchievementId == achievementId);
        Assert.Equal(goal.NeedCount, completed.Progress);
    }

    private Player ActivePlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "exploration-test", "exploration-test", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    private static ulong Progress(Player player, uint achievementId) =>
        Assert.Single(player.AchievementData().AchievementList, row => row.AchievementId == achievementId).Progress;
}
