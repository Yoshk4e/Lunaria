using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Msg;

namespace Lunaria.Game.World;

public sealed partial class MapManager : TrackedObject
{
    public bool IsSavepointUnlocked(ulong id) => _unlockedSavepoints.Contains(id);

    public bool IsTeleportUnlocked(ulong id) => _unlockedTeleports.Contains(id) || _assets.Maps.IsDefaultTeleport(id);

    public int UnlockSavepoint(ulong id)
    {
        if (!_assets.Maps.SavepointExists(id))
            return (int)EnmTextCode.EnmTextMapConfNotFound;

        if (_unlockedSavepoints.Contains(id))
            return (int)EnmTextCode.EnmTextCollectionAlreadyOp;

        if (_unlockedSavepoints.Count >= MaxSavepoints)
            return (int)EnmTextCode.EnmTextCountGroupLimit;

        _unlockedSavepoints.Add(id);
        Log.Stage("savepoint {SavepointId} unlocked on map {MapId}", id, SpawnMap);

        return 0;
    }

    public int BindSavepoint(ulong id)
    {
        if (!_assets.Maps.SavepointExists(id))
            return (int)EnmTextCode.EnmTextMapConfNotFound;

        if (!_unlockedSavepoints.Contains(id) || !IsOnLevelOf(id, SpawnMap))
            return (int)EnmTextCode.EnmTextMapCondition;

        if (Savepoint == id)
            return 0;

        Savepoint = id;

        return 0;
    }

    /// <summary>
    /// Quests set the savepoint before they leave a scripted world, so the way back leads there instead of the entrance.
    /// </summary>
    public int SetQuestSavepoint(ulong id)
    {
        if (_assets.Maps.Savepoint(id) is not { } npc || _assets.Maps.SavepointPos(id) is not { } pos)
            return (int)EnmTextCode.EnmTextMapConfNotFound;

        var code = UnlockSavepoint(id);

        if (code != 0 && code != (int)EnmTextCode.EnmTextCollectionAlreadyOp)
            return code;

        Savepoint = id;

        if (_assets.Maps.IsScriptedWorld(SpawnMap))
        {
            var map = ReturnPoint is { } origin && IsOnLevelOf(id, origin.MapId) ? origin.MapId : npc.MapId;
            ReturnPoint = new MapReturnPoint(map, pos.X, pos.Y, pos.Z, IsSynced: true);
        }

        return 0;
    }

    public int Activate(ulong id)
    {
        var code = UnlockSavepoint(id);

        if (code != 0 && code != (int)EnmTextCode.EnmTextCollectionAlreadyOp)
            return code;

        return BindSavepoint(id);
    }

    public int UnlockTeleport(ulong id)
    {
        if (!_assets.Maps.TeleportExists(id))
            return (int)EnmTextCode.EnmTextMapConfNotFound;

        if (_unlockedTeleports.Contains(id))
            return (int)EnmTextCode.EnmTextCollectionAlreadyOp;

        _unlockedTeleports.Add(id);
        Log.Stage("teleport {TeleportId} unlocked on map {MapId}", id, SpawnMap);

        return 0;
    }
}
