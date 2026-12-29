using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.World;

public sealed partial class MapManager : TrackedObject
{
    /// <summary>
    /// Use saved coordinates or a teleport when available, otherwise a savepoint in the destination world.
    /// </summary>
    public EnmBornPosType BornPosType
    {
        get
        {
            if (TeleportId != 0)
                return EnmBornPosType.EnmBornTeleport;

            return _positionIsSynced || Savepoint == 0
                ? EnmBornPosType.EnmBornPosition : EnmBornPosType.EnmBornSavePoint;
        }
    }

    /// <summary>
    /// Map ID 0 keeps the current map. Otherwise use the saved story return, bound savepoint, or map default.
    /// A quest spawn comes before the arrival of the caller, and both replace the position otherwise used.
    /// </summary>
    public EnterMapResult BeginEnter(ulong mapId, ulong teleportId, TaskSpawnPoint? arrival = null)
    {
        var target = mapId == 0 ? SpawnMap : mapId;

        if (!_assets.Maps.MapExists(target))
            return new EnterMapResult((int)EnmTextCode.EnmTextMapConfNotFound, SpawnMap);

        // Allow re-entry into the current scenario map even when it disables pawn control.
        if (!_assets.Maps.IsPlayable(target) && target != SpawnMap)
            return new EnterMapResult((int)EnmTextCode.EnmTextMapCondition, SpawnMap);

        if (teleportId != 0)
        {
            if (!_assets.Maps.TeleportExists(teleportId))
                return new EnterMapResult((int)EnmTextCode.EnmTextMapConfNotFound, SpawnMap);

            if (!IsTeleportUnlocked(teleportId))
                return new EnterMapResult((int)EnmTextCode.EnmTextMapCondition, SpawnMap);

            if (_assets.Maps.Teleport(teleportId)?.MapId != target)
                return new EnterMapResult((int)EnmTextCode.EnmTextMapCondition, SpawnMap);
        }

        Savepoint = SavepointForMap(target, Savepoint);
        if (target != SpawnMap)
        {
            if (!_assets.Maps.IsScriptedWorld(SpawnMap) && _assets.Maps.IsScriptedWorld(target))
                ReturnPoint = new MapReturnPoint(SpawnMap, _position.X, _position.Y, _position.Z, _positionIsSynced);

            SpawnMap = target;
            if (teleportId == 0 && ReturnPoint is { } origin && origin.MapId == target)
            {
                _position = (origin.X, origin.Y, origin.Z);
                _positionIsSynced = origin.IsSynced;
            } else
            {
                _position = DefaultSpawnPos(target);
                _positionIsSynced = false;
            }

            if (!_assets.Maps.IsScriptedWorld(target))
                ReturnPoint = null;
        }

        var prepared = PreparedSpawn is { } quest && quest.MapId == target ? quest : null;
        if (teleportId == 0 && (prepared ?? arrival) is { } spawn)
        {
            _position = (spawn.X, spawn.Y, spawn.Z);
            _positionIsSynced = true;
            ArrivedSpawn = spawn;
            if (prepared is not null) PreparedSpawn = null;
        }
        Log.Stage("map entry prepared for map {MapId} teleport {TeleportId} savepoint {Savepoint}, saved position {PositionSynced}, return map {ReturnMapId}",
            target, teleportId, Savepoint, _positionIsSynced, ReturnPoint?.MapId);
        TeleportId = teleportId;
        _locationSyncWorld = null;
        Phase = MapPhase.Entering;

        return new EnterMapResult(Code: 0, SpawnMap);
    }

    private (int X, int Y, int Z) DefaultSpawnPos(ulong mapId)
    {
        if (IsOnLevelOf(Savepoint, mapId) && _assets.Maps.SavepointPos(Savepoint) is { } pos)
            return pos;

        return _assets.Maps.SpawnPos(mapId) ?? _position;
    }

    public int FinishEnter()
    {
        if (Phase != MapPhase.Entering)
        {
            Log.Stage("map finish entry refused for map {MapId} in phase {Phase}", SpawnMap, Phase);
            return (int)EnmTextCode.EnmTextMapCondition;
        }

        Phase = MapPhase.Loaded;
        Log.Stage("map entry completed for map {MapId} teleport {TeleportId}", SpawnMap, TeleportId);
        return 0;
    }

    public Vector3Int SpawnPosition() => new() {
        X = _position.X,
        Y = _position.Y,
        Z = _position.Z
    };

    public Vector3Int SpawnRotation() => ArrivedSpawn is { } spawn && spawn.MapId == MapId
        ? new Vector3Int { X = spawn.Pitch, Y = spawn.Yaw, Z = spawn.Roll } : new Vector3Int();

    public int PrepareQuestSpawn(TaskSpawnPoint point)
    {
        if (!_assets.Maps.MapExists(point.MapId)) return (int)EnmTextCode.EnmTextMapConfNotFound;
        PreparedSpawn = point;
        return 0;
    }

    public void RestoreQuestFacing(TaskSpawnPoint point)
    {
        if (point.MapId != MapId) throw new InvalidOperationException("Quest facing belongs to another map");
        ArrivedSpawn = point;
        PreparedSpawn = null;
    }

    public void ClearQuestSpawn(uint type, uint task)
    {
        if (PreparedSpawn is not { } point || point.TaskType != type) return;
        var owner = _assets.Tasks.TaskOfStep(type, _assets.Tasks.StepOfAction(type, point.ActionId));
        if (owner == task) PreparedSpawn = null;
    }

    public bool RestoreReturnPosition(ulong mapId, (int X, int Y, int Z) position)
    {
        if (Phase != MapPhase.Idle || !_assets.Maps.IsPlayable(mapId))
            return false;

        SpawnMap = mapId;
        Savepoint = SavepointForMap(mapId, Savepoint);
        _position = position;
        _positionIsSynced = true;
        ReturnPoint = null;
        TeleportId = 0;

        return true;
    }

    /// <summary>
    /// Scripted worlds move walls and doors as the role walks past triggers and forget them at logout. Stand before the
    /// triggers again when a quest resumes at an earlier step. The open world keeps the position of the role.
    /// </summary>
    public bool RestoreSavePointPosition(ulong mapId, (int X, int Y, int Z) position)
    {
        if (Phase != MapPhase.Idle || mapId != SpawnMap || !_assets.Maps.IsScriptedWorld(mapId))
            return false;

        _position = position;
        _positionIsSynced = true;

        return true;
    }

    /// <summary>Ignore position syncs during loading because they belong to the previous map.</summary>
    public bool SyncPosition((int X, int Y, int Z) position, ulong? reportedMap = null)
    {
        if (Phase != MapPhase.Loaded)
            return false;

        UpdateLocationSyncWorld(reportedMap);
        if (_position == position && _positionIsSynced)
            return true;

        _position = position;
        _positionIsSynced = true;

        return true;
    }

    /// <summary>
    /// The districts of the open world are maps of one level, and walking from one to another loads nothing. The map
    /// reported with the position is the only notice of that change.
    /// </summary>
    public bool SyncLocation(ulong mapId, (int X, int Y, int Z) position)
    {
        if (!SyncPosition(position, mapId))
            return false;

        if (mapId == SpawnMap || !_assets.Maps.MapExists(mapId) || !_assets.Maps.ShareLevel(SpawnMap, mapId))
            return true;

        Log.Stage("walked from map {PreviousMap} to map {MapId}", SpawnMap, mapId);
        SpawnMap = mapId;
        TeleportId = 0;
        ArrivedSpawn = null;
        return true;
    }

    public (ulong MapId, ulong Savepoint) RebornPoint() => (SpawnMap, SavepointForMap(SpawnMap, Savepoint));

    private ulong SavepointForMap(ulong mapId, ulong preferred)
    {
        if (_unlockedSavepoints.Contains(preferred) && IsOnLevelOf(preferred, mapId))
            return preferred;

        for (var i = _unlockedSavepoints.Count - 1; i >= 0; i--)
        {
            if (IsOnLevelOf(_unlockedSavepoints[i], mapId))
                return _unlockedSavepoints[i];
        }

        // The client has the default savepoints unlocked from the start, so a first visit arrives at one of them.
        return _assets.Maps.DefaultSavepoints.FirstOrDefault(id => IsOnLevelOf(id, mapId));
    }

    private bool IsOnLevelOf(ulong savepoint, ulong mapId) =>
        _assets.Maps.Savepoint(savepoint) is { } npc && _assets.Maps.ShareLevel(npc.MapId, mapId);

    public void Respawn()
    {
        _locationSyncWorld = null;
        Savepoint = SavepointForMap(SpawnMap, Savepoint);
        _position = DefaultSpawnPos(SpawnMap);
        _positionIsSynced = false;
        ReturnPoint = null;
        TeleportId = 0;

        if (_assets.Maps.Savepoint(Savepoint) is { } npc && npc.MapId != SpawnMap)
            SpawnMap = npc.MapId;

    }
}
