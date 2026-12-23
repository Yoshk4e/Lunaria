using Msg;

namespace Lunaria.Game.World;

public sealed partial class MapManager
{
    public int CheckTeleport(ulong id, Vector3Int? location)
    {
        if (id != 0)
        {
            if (!_assets.Maps.TeleportExists(id)) return (int)EnmTextCode.EnmTextMapConfNotFound;
            return IsTeleportUnlocked(id) ? 0 : (int)EnmTextCode.EnmTextMapCondition;
        }

        // Named teleports are permission checks; ID zero records a local scripted relocation.
        if (location is null || !SyncPosition((location.X, location.Y, location.Z)))
            return (int)EnmTextCode.EnmTextMapCondition;
        ArrivedSpawn = null;
        return 0;
    }
}
