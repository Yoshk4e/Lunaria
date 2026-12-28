using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client retries a lost hotel battle in place and asks for the team vitals again.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRetryVitalsTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint BattleRoom = 1101;

    [Theory]
    [InlineData(EBattleResultType.EnmBattleResultTypeDeadFail)]
    [InlineData(EBattleResultType.EnmBattleResultTypeTimeoutFail)]
    public void ALostBattleRestoresTheWholeTeam(EBattleResultType result)
    {
        var (player, member) = Fight(result);

        Assert.True(player.TeamCharacterMaxHp(member) > 0);
        Assert.Equal(player.TeamCharacterMaxHp(member), player.TeamCharacterHp(member));
        Assert.True(player.Wanted.IsRunning);
        Assert.Equal(0u, player.Wanted.ReviveCount);
    }

    [Fact]
    public void AWonBattleKeepsAFallenMemberDown()
    {
        var (player, member) = Fight(EBattleResultType.EnmBattleResultTypeSuccess);

        Assert.Equal(0, player.TeamCharacterHp(member));
    }

    private (Player Player, ulong Member) Fight(EBattleResultType result)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { Current = run.Current with { EventId = BattleRoom, EventDone = false } });

        var field = player.Wanted.Npcs().Select(npc => fixture.Data.Wanted.Npc(npc.Id)!)
            .First(npc => npc.NpcType == (uint)WantedNpcType.NormalBattle).Params;
        const EBattleType type = EBattleType.EnmBattleTypeWanted;
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = type, BattleFieldId = field, BattlePlayId = field }));
        var battle = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleUid = battle, BattleType = type, BattleFieldId = field }));

        var member = player.CurrentTeamMembers().First();
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleUid = battle, BattleType = type, BattleFieldId = field, BattlePlayId = field, BattleResult = result,
            CharacterData = { new CharacterAttribInfo { InstId = member, CurrentHp = 0, PermanentLiquid = 0 } }
        }).Result);
        return (player, member);
    }
}
