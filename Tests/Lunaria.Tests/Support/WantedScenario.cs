using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Tests;

internal static class WantedScenario
{
    public static PWantedPosterNPC FirstBattle(Player player)
    {
        var npc = Assert.Single(player.Wanted.Npcs().Select(n => player.Assets.Wanted.Npc(n.Id)!),
            n => n.NpcType == (uint)WantedNpcType.NormalBattle);
        Assert.True(player.Wanted.MatchesBattle(npc.Params));
        return npc;
    }

    public static void StartBattle(Player player, uint field)
    {
        const EBattleType type = EBattleType.EnmBattleTypeWanted;
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = type, BattleFieldId = field, BattlePlayId = field }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = type, BattleFieldId = field
        }));
    }

    public static void AtRoom(GameData data, WantedManager manager, uint step, uint room)
    {
        var run = manager.CaptureRun()!;
        var process = data.Wanted.StepsOf(run.RouteId, step).Single();
        Assert.Contains(process.Pool.SelectMany(data.WantedEventPools.Entries), row => row.EventId == room);
        manager.Load([], run with {
            Step = step,
            Current = new WantedStepSnapshot(EnmWantedStepStatus.EnmWssStart, process.Id, room, false, [])
        });
    }
}
