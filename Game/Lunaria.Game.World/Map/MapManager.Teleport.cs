using Msg;

namespace Lunaria.Game.World;

public sealed partial class MapManager
{
    public int CheckSubLevelTeleport(ulong mapId, Vector3Int location)
    {
        if (_assets.Maps.Map(mapId) is not { } target || _assets.Maps.Map(MapId) is not { } current
            || target.WorldId != current.WorldId || !SyncPosition((location.X, location.Y, location.Z)))
            return (int)EnmTextCode.EnmTextMapCondition;

        // Local streaming does not run the EnterMap/FinEnterMap handshake.
        SpawnMap = mapId;
        Savepoint = SavepointForMap(mapId, Savepoint);
        TeleportId = 0;
        ArrivedSpawn = null;
        return 0;
    }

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
