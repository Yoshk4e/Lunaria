using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    internal void GrantActivityTrust(AffinityEventType type, IReadOnlyList<ulong> recipients, uint parameter = 0, uint count = 1)
    {
        RefreshAffinityDay();

        foreach (var uid in recipients.Distinct())
        {
            if (Characters.Get(uid) is not {} character || assets.Affinity.Level(character.CharacterId, 1) is null
                                                        || CheckAffinityCharacter(uid) != 0) continue;

            ApplyAffinityVisitorEvent(uid, type, parameter, count);
        }
        RefreshGlobalUnlocks();
        RefreshLetters();
    }

    internal void GrantBattleTrust(EBattleType type, IReadOnlyList<ulong> members)
    {
        if (type is EBattleType.EnmBattleTypeExpose or EBattleType.EnmBattleTypePatrol
            or EBattleType.EnmBattleTypeWorldBoss or EBattleType.EnmBattleTypeBoss)
            GrantActivityTrust(AffinityEventType.WorldBattle, members);
    }

    internal void GrantDungeonTrust(ulong dungeon, uint count, IReadOnlyList<ulong> members)
    {
        if (assets.Dungeons.Dungeon(dungeon) is not {} row || dungeon > uint.MaxValue) return;

        GrantActivityTrust(AffinityEventType.DungeonTypeId, members, row.DungeonTypeId, count);
        GrantActivityTrust(AffinityEventType.DungeonId, members, checked((uint)dungeon), count);
    }
}
