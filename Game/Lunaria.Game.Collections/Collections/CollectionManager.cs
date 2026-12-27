using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Collections;

/// <summary>
/// The client uses row IDs from p_worldcollectobjtable to find objects in the level. Quest collectables use their
/// task persistent row ID and are sent with their position. Save only objects the player has touched. Other objects
/// use their default state.
/// </summary>
public sealed partial class CollectionManager(GameData assets) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Collections");

    public const int MaxNodes = 4096;
    private readonly TrackedSet<uint> __tracked_gathered = [];
    [Tracked]
    private partial TrackedSet<uint> _gathered { get; }

    private readonly TrackedSortedDictionary<ulong, CollectionState> __tracked_nodes = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, CollectionState> _nodes { get; }

    public IReadOnlySet<uint> Gathered => _gathered;

    private readonly TrackedSet<ulong> __tracked_collectedInstances = [];
    [Tracked] private partial TrackedSet<ulong> _collectedInstances { get; }
    public IReadOnlyCollection<ulong> CollectedInstances => _collectedInstances;

    public void LoadCollectedInstances(IEnumerable<ulong> saved)
    {
        _collectedInstances.Clear();
        _collectedInstances.UnionWith(saved.Where(id => PlacementOf(id) is not null));
        _collectedInstances.UnionWith(_nodes.Values.Where(node => node.Status == EnmCollectionStatus.EcsCollected)
            .Select(node => node.Uniq));
        AcceptLoadedState();
    }

    public IReadOnlyDictionary<ulong, CollectionState> Entries => _nodes;

    public int Count => _nodes.Count;

    public bool IsEmpty => _nodes.Count == 0;

    public void LoadGathered(IEnumerable<uint> gathered)
    {
        _gathered.Clear();
        _gathered.UnionWith(gathered.Where(assets.Collections.Exists));
        _gathered.UnionWith(_nodes.Values.Where(node => node.Status == EnmCollectionStatus.EcsCollected).Select(node => node.Cfg));
    }

    /// <summary>
    /// Ignore nodes from older saves that do not match a placed object and its template.
    /// </summary>
    public void Load(
        IEnumerable<(ulong Uniq, uint Cfg, int Status, DateTimeOffset StatusTime, ulong Block, (int X, int Y, int Z) Position)> persisted
    )
    {
        _nodes.Clear();
        _gathered.Clear();
        _collectedInstances.Clear();

        foreach (var row in persisted
                     .DistinctBy(r => r.Uniq)
                     .OrderBy(r => r.Uniq)
                     .Take(MaxNodes))
        {
            if (PlacementOf(row.Uniq) is not { } placed || placed.Template != row.Cfg)
                continue;

            if (!Enum.IsDefined(typeof(EnmCollectionStatus), row.Status))
                continue;

            _nodes[row.Uniq] = FromPlacement(placed, (EnmCollectionStatus)row.Status, row.StatusTime);
        }

        AcceptLoadedState();
    }

    /// <summary>Current state of a placed object, or null if the id has no placement.</summary>
    public CollectionState? Get(ulong uniq)
    {
        if (_battleChests.TryGetValue(uniq, out var chest))
            return chest;

        if (_nodes.TryGetValue(uniq, out var node))
            return node;

        return PlacementOf(uniq) is { } placed
            ? FromPlacement(placed, placed.Locked ? EnmCollectionStatus.EcsLock : EnmCollectionStatus.EcsCanCollect,
                DateTimeOffset.UnixEpoch)
            : null;
    }

    /// <summary>Opens a sealed object. The saved node keeps it open after its patrol respawns or its quest resets.</summary>
    public CollectionState? Unlock(ulong uniq, DateTimeOffset now)
    {
        if (Get(uniq) is not { Status: EnmCollectionStatus.EcsLock } node)
            return null;

        Log.Event("collection {UniqId} with config {ConfigId} unlocked", uniq, node.Cfg);
        return _nodes[uniq] = node with { Status = EnmCollectionStatus.EcsCanCollect, StatusTime = now };
    }

    public bool IsTaskObject(ulong uniq) => assets.Collections.TaskCollection(uniq) is not null;

    public IReadOnlyList<CollectionState> ListBlock(ulong blockId, DateTimeOffset now)
    {
        var placed = assets.Collections.WorldObjects(blockId);
        var list = new List<CollectionState>(placed.Count);

        foreach (var row in placed)
        {
            TryRefreshOne(row.Id, now);
            list.Add(Get(row.Id)!);
        }

        return list;
    }

    public IReadOnlyList<CollectionState> RefreshDue(DateTimeOffset now)
    {
        var revived = new List<CollectionState>();

        foreach (var uniq in _nodes.Keys.ToList())
        {
            if (TryRefreshOne(uniq, now))
                revived.Add(_nodes[uniq]);
        }

        return revived;
    }

    public bool TryRefreshOne(ulong uniq, DateTimeOffset now)
    {
        if (!_nodes.TryGetValue(uniq, out var node))
            return false;

        if (node.Status is not (EnmCollectionStatus.EcsCollected or EnmCollectionStatus.EcsDestroyed))
            return false;

        var period = assets.Collections.Respawn(node.Cfg);

        if (!period.ResetsEver || !period.HasReset(node.StatusTime, now))
            return false;

        _nodes[uniq] = FromPlacement(PlacementOf(uniq)!.Value, EnmCollectionStatus.EcsCanCollect, now);

        return true;
    }

    public OneCollectionData ToOneCollectionData(CollectionState node)
    {
        if (node.Uniq >= DynamicBeginUid && PlacementOf(node.Uniq) is null)
            return ToBattleChestData(node);

        var placed = PlacementOf(node.Uniq);

        return new OneCollectionData {
            UniqId = node.Uniq,
            CfgId = node.Cfg,
            Status = node.Status,
            StatusTime = ToStatusTime(node.StatusTime),
            BlockId = node.Block,
            Location = new Vector3Int { X = node.X, Y = node.Y, Z = node.Z },
            Rotation = placed is { } at ? new Rotator { Yaw = at.Yaw, Pitch = at.Pitch, Roll = at.Roll } : new Rotator(),
            // The client files table objects under StaticServerLocateItemMap[from_id] and matches the level placement.
            // Task objects go to DynamicTaskServerItemMap and are spawned from location and rotation alone.
            FromType = placed is { Task: true } ? EnmCollectionFromType.EcollectFromTask : EnmCollectionFromType.EcollectFromTable,
            FromId = node.Uniq,
            FromLocation = new Vector3Int { X = node.X, Y = node.Y, Z = node.Z }
        };
    }

    /// <summary>Where an object stands: a p_worldcollectobjtable row, or a quest collectable on its task map.</summary>
    private Placement? PlacementOf(ulong uniq)
    {
        if (assets.Collections.WorldObject(uniq) is { } world)
        {
            return new Placement(world.Id, world.TemplateId, world.BlockId,
                (int)MathF.Round(world.PosX), (int)MathF.Round(world.PosY), (int)MathF.Round(world.PosZ),
                (int)MathF.Round(world.Direction), (int)MathF.Round(world.Pitch), (int)MathF.Round(world.Roll),
                // Lockpicking starts from the locked state only (BP_InteractableObjectCollectable_Door, _ChestOpenLock).
                Locked: world.CollectUnlockType is CollectUnlockType.BattleWin or CollectUnlockType.TaskStepFinish
                    or CollectUnlockType.LockPicking, Task: false);
        }

        return assets.Collections.TaskCollection(uniq) is { } task
            ? new Placement(task.Id, task.TemplateId, task.MapId, task.X, task.Y, task.Z, task.Yaw, task.Pitch, task.Roll,
                Locked: false, Task: true)
            : null;
    }

    private static CollectionState FromPlacement(Placement placed, EnmCollectionStatus status, DateTimeOffset time) =>
        new(placed.Id, placed.Template, status, time, placed.Block, placed.X, placed.Y, placed.Z);

    private readonly record struct Placement(
        ulong Id, uint Template, ulong Block, int X, int Y, int Z, int Yaw, int Pitch, int Roll, bool Locked, bool Task);

    private static uint ToStatusTime(DateTimeOffset moment)
    {
        var unix = moment.ToUnixTimeSeconds();
        return unix < 0 ? 0 : unix > uint.MaxValue ? uint.MaxValue : (uint)unix;
    }

}
