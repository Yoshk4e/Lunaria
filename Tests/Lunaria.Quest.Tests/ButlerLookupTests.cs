using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class ButlerLookupTests(QuestGameplayFixture fixture)
{
    private const uint RidingGroup = 9;
    private const uint StarterResidence = 100100221;
    private const uint SecondResidence = 100100311;
    private ButlerAssets Assets => fixture.Data.Butlers;

    [Fact]
    public void SkillLevelsResolveWithinTheirGroup()
    {
        foreach (var group in Assets.Groups)
            for (uint level = 1; level <= Assets.Maximum(group); level++)
            {
                var skill = Assert.IsType<PHouseInteriorButlerSkillTable>(Assets.Skill(group, level));
                Assert.Equal(group, skill.SkillGroup);
                Assert.Equal(level, skill.SkillLevel);
            }

        Assert.Null(Assets.Skill(RidingGroup, 0));
        Assert.Null(Assets.Skill(RidingGroup, Assets.Maximum(RidingGroup) + 1));
        Assert.Null(Assets.Skill(uint.MaxValue, 1));
    }

    [Theory]
    [InlineData(StarterResidence, RidingGroup, 2u)]
    [InlineData(SecondResidence, RidingGroup, 3u)]
    [InlineData(100200621u, RidingGroup, 0u)]
    [InlineData(StarterResidence, 3u, 1u)]
    [InlineData(uint.MaxValue, RidingGroup, 0u)]
    public void CapsRemainSpecificToEachHouse(uint house, uint group, uint expected)
    {
        Assert.Equal(expected, Assets.HouseCap(house, group));
    }

    [Fact]
    public void EffectiveLevelUsesOnlyOwnedHouseCaps()
    {
        var manager = new ButlerManager(Assets);
        manager.Load([new(RidingGroup, 3)]);

        Assert.Equal(0u, manager.Level(RidingGroup, _ => false));
        Assert.Equal(2u, manager.Level(RidingGroup, house => house == StarterResidence));
        Assert.Equal(3u, manager.Level(RidingGroup, house => house == SecondResidence));
    }

    [Fact]
    public void EffectsRequireAnOwnedActiveResidence()
    {
        var manager = new ButlerManager(Assets);
        manager.Load([new(RidingGroup, 3)]);
        Assert.Empty(manager.Effects(house => house == StarterResidence));

        manager.SetResidents(StarterResidence, [], 1);

        Assert.Empty(manager.Effects(_ => false));
        var riding = Assert.Single(manager.Effects(house => house == StarterResidence), row => row.SkillGroup == RidingGroup);
        Assert.Equal(2u, riding.SkillLevel);
    }

    [Theory]
    [InlineData(2u, 0u, 10u)]
    [InlineData(5u, 6000301u, 12u)]
    public void PeriodicRulesKeepBothNativeFormats(uint group, uint drop, uint amount)
    {
        var skill = Assets.Skill(group, 1)!;
        var rule = Assets.Periodic(skill);

        Assert.Equal(new ButlerPeriodicRule(86400, 259200, drop, amount), rule);
        Assert.Same(rule, Assets.Periodic(skill));
    }

    [Fact]
    public void DungeonRulesKeepTheirTypesAndCounts()
    {
        var weekly = Assets.DungeonRule(Assets.Skill(3, 1)!);
        var sweep = Assets.DungeonRule(Assets.Skill(4, 1)!);

        Assert.Equal([19u], weekly.DungeonTypes);
        Assert.Equal(1u, weekly.Count);
        Assert.Equal([10u, 11u, 12u, 13u, 14u], sweep.DungeonTypes);
        Assert.Equal(2u, sweep.Count);
    }

    [Fact]
    public void ScalarRulesKeepTheirNativeValues()
    {
        Assert.Equal(25u, Assets.ScalarValue(Assets.Skill(8, 1)!));
        Assert.Equal(1u, Assets.ScalarValue(Assets.Skill(RidingGroup, 1)!));
    }
}
