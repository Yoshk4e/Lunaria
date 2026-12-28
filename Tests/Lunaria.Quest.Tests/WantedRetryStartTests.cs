using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client can leave a retried hotel battle without having reported its start.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRetryStartTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint BattleRoom = 1101;
    private const EBattleType Type = EBattleType.EnmBattleTypeWanted;

    [Fact]
    public void ARetryWonWithoutAStartCompletesTheStep()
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

        Enter(player, field);
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = Type, BattleFieldId = field
        }));
        Assert.False(Leave(player, field, EBattleResultType.EnmBattleResultTypeDeadFail).WantedStepCompleted);
        Assert.False(player.Wanted.CaptureRun()!.Current.EventDone);

        Enter(player, field);
        Assert.True(Leave(player, field, EBattleResultType.EnmBattleResultTypeSuccess).WantedStepCompleted);
        Assert.True(player.Wanted.CaptureRun()!.Current.EventDone);
    }

    private static void Enter(Player player, uint field) => Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
        BattleType = Type, BattleFieldId = field, BattlePlayId = field
    }));

    private static Player.BattleLeaveOutcome Leave(Player player, uint field, EBattleResultType result)
    {
        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = Type, BattleFieldId = field, BattlePlayId = field, BattleResult = result
        });
        Assert.Equal(0, outcome.Result);
        return outcome;
    }
}
