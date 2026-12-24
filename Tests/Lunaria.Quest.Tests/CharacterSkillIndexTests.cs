using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CharacterSkillIndexTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void MaleSkillsUseTalentReferences()
    {
        Assert.Equal(new uint[] { 10021, 10022, 10023, 10024, 10025 },
            fixture.Data.Characters.StartingSkillGroups(1002).Select(group => group.Group));
    }
}
