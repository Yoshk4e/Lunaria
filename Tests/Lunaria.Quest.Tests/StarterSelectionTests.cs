using Lunaria.Game.Characters;
using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StarterSelectionTests(QuestGameplayFixture fixture)
{
    private Player Role(EnmGender gender, bool initialized = true)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)gender, initialized, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    private static void CompleteNaming(Player player, EnmGender gender)
    {
        player.Roles.Refresh(new(1, 1, 0, "tester", "", (int)gender, true, 0, 0, 0, null));
        player.ApplyStarterSelection();
    }

    [Theory]
    [InlineData(EnmGender.Male, 1002u)]
    [InlineData(EnmGender.Female, 1001u)]
    public void NamedRoleStartsWithSelectedProtagonist(EnmGender gender, uint expected)
    {
        var player = Role(gender);
        player.GrantStarterState();
        var character = Assert.Single(player.Characters.All);
        Assert.Equal(expected, character.CharacterId);
        Assert.Equal(character.InstId, Assert.Single(player.Teams.CurrentTeam()!.Members).InstId);
        Assert.Equal(expected, Assert.Single(player.Teams.CurrentTeam()!.Members).CharacterId);
        Assert.Equal(fixture.Data.Characters.StartingSkillGroups(expected).Select(group => group.Group).Order(),
            player.Skills.SkillGroups().Select(group => group.Group).Order());
        Assert.Equal(5, player.Skills.SkillGroups().Count);
    }

    [Theory]
    [InlineData(EnmGender.Male, 1002u)]
    [InlineData(EnmGender.Female, 1001u)]
    public void NamingKeepsTheStarterInstance(EnmGender gender, uint expected)
    {
        var player = Role(default, initialized: false);
        player.GrantStarterState();
        var instance = Assert.Single(player.Characters.All).InstId;
        var minted = player.Guid.LastMinted;
        CompleteNaming(player, gender);
        var character = Assert.Single(player.Characters.All);
        Assert.Equal(instance, character.InstId);
        Assert.Equal(expected, character.CharacterId);
        Assert.Equal(expected, Assert.Single(player.Teams.CurrentTeam()!.Members).CharacterId);
        Assert.Equal(minted, player.Guid.LastMinted);
        Assert.False(player.ApplyStarterSelection());
    }

    [Fact]
    public void NamingDropsOnlyUnownedSkillGroups()
    {
        var player = Role(default, initialized: false);
        player.GrantStarterState();
        Assert.True(player.Characters.Add(player.Guid, 1003).Ok);
        player.Skills.GrantStarter(player.Characters);
        CompleteNaming(player, EnmGender.Male);
        var expected = new[] { 1002u, 1003u }
            .SelectMany(fixture.Data.Characters.StartingSkillGroups).Select(group => group.Group).Order();
        Assert.Equal(expected, player.Skills.SkillGroups().Select(group => group.Group).Order());
    }

    [Fact]
    public void PartnerRemainsTemporaryAfterMaleSelection()
    {
        var player = Role(default, initialized: false);
        player.GrantStarterState();
        CompleteNaming(player, EnmGender.Male);
        player.Map.Load(205001001001, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        player.Tasks.Load([(1u, 10001u, 1000143ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        Assert.Equal(1001u, Assert.Single(player.ActiveTemporaryTeam!.Members).CharacterId);
        Assert.Equal(1002u, Assert.Single(player.Characters.All).CharacterId);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
        Assert.Equal(1002u, Assert.Single(player.CurrentTeamData().TeamData.MemberData).CharacterId);
    }

    [Fact]
    public void LoginDoesNotRepairExistingProtagonist()
    {
        var player = Role(EnmGender.Male);
        player.Characters.Load([new CharacterState { InstId = 2, CharacterId = 1001, Level = 1 }]);
        player.InitializeRoleState(DateTimeOffset.UtcNow, hasSave: true);
        Assert.Equal(1001u, Assert.Single(player.Characters.All).CharacterId);
    }

    [Fact]
    public void NamingBeforeRoleActivationDoesNotGrant()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.False(player.ApplyStarterSelection());
        Assert.Empty(player.Characters.All);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        Assert.Equal(1002u, Assert.Single(player.Characters.All).CharacterId);
    }
}
