using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool DungeonUsesTemporaryTeam(ulong id) => assets.Dungeons.Dungeon(id) is {} dungeon
                                                       && assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!.DungeonTeamType
                                                           is DungeonTeamType.WorldDungeon or DungeonTeamType.ConfigTeam;

    private bool PrepareDungeonTeam(ulong id)
    {
        var dungeon = assets.Dungeons.Dungeon(id)!;
        var type = assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!;

        if (type.DungeonTeamType == DungeonTeamType.ConfigTeam)
        {
            var config = assets.TmpTeams.GetBySrc(dungeon.TmpTeamId);
            return config is not null && CreateFixedSelection(EnmTmpTeamType.Dungeon, dungeon.DungeonTypeId, 0, config) is not null;
        }

        return type.DungeonTeamType == DungeonTeamType.WorldDungeon ?
            QueryTemporaryTeam((int)EnmTmpTeamType.Dungeon, dungeon.DungeonTypeId)?.MemberData.Count > 0 :
            CurrentTeamMembers().Count > 0;
    }
}
