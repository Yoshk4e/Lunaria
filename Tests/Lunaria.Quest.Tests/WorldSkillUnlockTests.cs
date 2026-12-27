using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WorldSkillUnlockTests(QuestGameplayFixture fixture)
{
    private const uint RidingNode = 1001;
    private const uint HorseTree = 2;
    private const uint SkillBook = 22100001;
    private const uint RideFeature = 50;
    private const uint WindDuctFeature = 51;
    private const uint RideSystem = 4;

    private Player Role()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    [Fact]
    public void LearningToRideUnlocksTheHorse()
    {
        var player = Role();
        Assert.False(player.IsSystemUnlocked(RideSystem));

        player.GrantRewards([new ItemGrant(SkillBook, 1)], EnmItemReason.EnmItemChangeGm);
        Assert.Equal(0, player.UpgradeWorldSkill(RidingNode, HorseTree).Result);

        Assert.True(player.IsSystemUnlocked(RideSystem));
    }

    [Fact]
    public void RoleThatAlreadyLearnedToRideIsUnlockedWhenLoaded()
    {
        var player = Role();
        player.WorldSkills.Load(new WorldSkillSave { Nodes = [new WorldSkillNode(RidingNode, 1)] });

        Assert.True(player.IsSystemUnlocked(RideSystem));
        var features = player.UnlockData().UnlockFeatureList.Select(row => row.FeatureId).ToArray();
        Assert.Contains(RideFeature, features);
        Assert.DoesNotContain(WindDuctFeature, features);
    }
}
