using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoryTeamTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(100010146ul, 12u)]
    [InlineData(100010135ul, 13u)]
    public void PersistentObjectSelectsItsTeam(ulong source, uint expected)
    {
        Assert.Equal(expected, fixture.Data.TmpTeams.Resolve(EnmTmpTeamType.World, source, 1)!.Id);
        Assert.Null(fixture.Data.TmpTeams.Resolve(EnmTmpTeamType.World, source, 2));
    }

    [Fact]
    public void ScenarioCanSwitchTeamsAfterBattleEntry()
    {
        var player = new Player(1, fixture.Data);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001, BattlePlayId = 100017601
        }));
        var source = new TeamSrc { Src = 100010135, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        var members = player.CurrentTeamMembers().ToArray();
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
        Assert.All(members, id => Assert.True(player.IsBattleParticipant(id)));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.Equal(members, player.CurrentTeamMembers());
    }

    [Fact]
    public void StartedBattleAllowsOnlyTheExistingTeam()
    {
        var player = new Player(1, fixture.Data);
        var source = new TeamSrc { Src = 100010146, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001,
            BattleUid = player.CurrentBattle!.Uid
        }));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.NotEqual(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.NotEqual(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
    }
}
