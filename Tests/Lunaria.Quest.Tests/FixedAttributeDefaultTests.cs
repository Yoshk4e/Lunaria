using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class FixedAttributeDefaultTests(QuestGameplayFixture fixture)
{
    private const int ShieldEffectScale = 1152;
    private const int AttackSpeedRatio = 505;

    [Fact]
    public void CharacterFixedValuesReplaceGenericDefaults()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        var attributes = player.OutsideAttributes(Assert.Single(player.Characters.All).InstId).AttribData;

        // The generic default is 1000; every character row overrides it.
        Assert.Equal(10_000, Assert.Single(attributes, row => row.AttribType == ShieldEffectScale).TotalBase);
        // Character rows do not define this one, so the generic default still applies.
        Assert.Equal(10_000, Assert.Single(attributes, row => row.AttribType == AttackSpeedRatio).TotalBase);
    }
}
