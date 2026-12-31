using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public readonly record struct CollectionSpawnEntry(uint CollectionId, uint Weight);

/// <summary>
/// Drop_ID selects item rewards. A chest's CollectionDropId names weighted groups. Each group draws one collection
/// whose Drop_ID is granted. World objects are the placed instances the client binds to by id.
/// </summary>
public sealed class CollectionAssets
{
    private readonly Dictionary<uint, PCollectionTable> _collections = [];
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _drops = [];
    private readonly DropTableAssets _serverDrops;
    private readonly LimitAssets _limits;
    private readonly Dictionary<(uint DropId, uint GroupId), IReadOnlyList<CollectionSpawnEntry>> _spawnGroups = [];
    private readonly Dictionary<uint, IReadOnlyList<CollectionSpawnEntry>[]> _spawnGroupsByDrop;
    private readonly Dictionary<ulong, PWorldCollectObjTable> _worldObjects = [];
    private readonly Dictionary<ulong, PWorldCollectObjTable[]> _worldObjectsByBlock = [];
    private readonly Dictionary<(CollectUnlockType Type, ulong Param), IReadOnlyList<PWorldCollectObjTable>> _lockedObjects = [];
    private readonly Dictionary<ulong, TaskCollection> _taskCollections = [];

    /// <summary>ETaskObjectSystemType.Normal: the task persistent rows the server places as collectables.</summary>
    public const uint TaskCollectionSystemType = 4;

    public CollectionAssets(
        IReadOnlyDictionary<string, PCollectionTable> collections,
        IReadOnlyDictionary<string, PCollectionDropTable> spawns,
        IReadOnlyDictionary<string, PWorldCollectObjTable> worldObjects,
        IEnumerable<PTaskPersistentTable> taskObjects,
        IEnumerable<PDropTableSystem> drops,
        ItemAssets items,
        LimitAssets limits,
        DropTableAssets serverDrops
    )
    {
        _limits = limits;
        _serverDrops = serverDrops;
        LoadRewards(drops, items);

        foreach (var row in collections.Values)
        {
            if (row.LiquidValue.Count > 0 && row.LiquidRestore is null)
                throw new ResourceException("P_CollectionTable.json", $"collection {row.Id} has invalid LiquidValue");
            _collections[row.Id] = row;
        }

        // Skip placements whose template is unknown: the client could not collect them either.
        foreach (var row in worldObjects.Values.Where(r => r.Id != 0 && _collections.ContainsKey(r.TemplateId)))
        {
            _worldObjects[row.Id] = row;
        }

        foreach (var block in _worldObjects.Values.GroupBy(r => r.BlockId))
        {
            _worldObjectsByBlock[block.Key] = block.OrderBy(r => r.Id).ToArray();
        }

        foreach (var group in _worldObjects.Values.SelectMany(row => row.UnlockParam.Distinct(), (row, param) => (row, param))
                     .GroupBy(entry => (entry.row.CollectUnlockType, entry.param)))
            _lockedObjects[group.Key] = Array.AsReadOnly(group.Select(entry => entry.row).OrderBy(row => row.Id).ToArray());

        foreach (var row in taskObjects.Where(r => r.SystemType == TaskCollectionSystemType && r.Id != 0))
        {
            if (!_collections.ContainsKey(row.TemplateId) || _worldObjects.ContainsKey(row.Id)
                                                          || Triple(row.Position) is not { } at)
                continue;

            var turn = Triple(row.Rotation) ?? (0, 0, 0);

            _taskCollections[row.Id] = new TaskCollection(row.Id, row.TaskType, row.TaskId, row.StepIdStart,
                Math.Max(row.StepIdEnd, row.StepIdStart), row.MapId, row.TemplateId, at.A, at.B, at.C,
                turn.A, turn.B, turn.C);
        }

        foreach (var group in spawns.Values.GroupBy(r => (r.CollectionDropId, r.GroupId)))
        {
            _spawnGroups[group.Key] = Array.AsReadOnly(group
                .Where(r => r.CollectionId != 0 && r.Weight > 0)
                .OrderBy(r => r.Id)
                .Select(r => new CollectionSpawnEntry(r.CollectionId, r.Weight))
                .ToArray());
        }

        _spawnGroupsByDrop = _spawnGroups.GroupBy(entry => entry.Key.DropId).ToDictionary(group => group.Key,
            group => group.OrderBy(entry => entry.Key.GroupId).Select(entry => entry.Value).ToArray());

        if (_collections.Count == 0)
            throw new ResourceException("P_CollectionTable.json", "p_collectiontable has no rows");
    }

    public int Count => _collections.Count;

    private void LoadRewards(IEnumerable<PDropTableSystem> drops, ItemAssets items)
    {
        foreach (var drop in drops.Where(row => row.FixedDrop.Count > 0 && row.SubDrops.Count == 0 && row.DropGroupId.Count == 0))
        {
            var rewards = RewardStrings.Parse(drop.Id, drop.FixedDrop);
            var normalized = new List<ItemGrant>();

            foreach (var grant in rewards)
            {
                var itemId = items.Exists(grant.ItemId) ? grant.ItemId : items.CurrencyItemFor(checked((int)grant.ItemId));

                if (itemId is null)
                    break;

                normalized.Add(grant with { ItemId = itemId.Value });
            }

            if (normalized.Count == rewards.Count)
                _drops[drop.Id] = normalized;
        }
    }

    public bool Exists(uint collectionId) => _collections.ContainsKey(collectionId);

    public PCollectionTable? Get(uint collectionId) => _collections.GetValueOrDefault(collectionId);

    public bool CanResolveRewards(uint collectionId)
    {
        if (_collections.GetValueOrDefault(collectionId) is not { } row || !row.DropId.All(CanResolveDrop))
            return false;
        if (row.CollectionDropId == 0) return true;

        var groups = _spawnGroupsByDrop.GetValueOrDefault(row.CollectionDropId) ?? [];

        return groups.Length > 0 && groups.All(group => group.Count > 0 && group.All(entry =>
            _collections.GetValueOrDefault(entry.CollectionId) is { } candidate && candidate.DropId.All(CanResolveDrop)));
    }

    /// <summary>Rewards of one opening: the collection's own Drop_ID, then one weighted draw per chest group.</summary>
    public IReadOnlyList<ItemGrant> Rewards(uint collectionId, Random rng)
    {
        if (!CanResolveRewards(collectionId)) return [];

        var row = _collections[collectionId];
        var grants = row.DropId.SelectMany(id => RollDrop(id, rng)).ToList();

        if (row.CollectionDropId == 0)
            return grants;

        foreach (var group in _spawnGroupsByDrop[row.CollectionDropId])
        {
            if (Draw(group, rng) is { } drawn && drawn != collectionId)
                grants.AddRange(_collections[drawn].DropId.SelectMany(id => RollDrop(id, rng)));
        }

        return grants;
    }

    private bool CanResolveDrop(uint id) => _serverDrops.Exists(id) || _drops.ContainsKey(id);

    // System rows can hold only UI previews; server rows contain the actual payout rolls.
    private IReadOnlyList<ItemGrant> RollDrop(uint id, Random random) =>
        _serverDrops.Exists(id) ? _serverDrops.Roll(id, random) : _drops[id];

    private static uint? Draw(IReadOnlyList<CollectionSpawnEntry> pool, Random rng)
    {
        var total = pool.Sum(entry => (long)entry.Weight);

        if (total <= 0)
            return null;

        var roll = rng.NextInt64(total);

        foreach (var (id, weight) in pool)
        {
            if (roll < weight)
                return id;

            roll -= weight;
        }

        return null;
    }

    public int WorldObjectCount => _worldObjects.Count;

    public PWorldCollectObjTable? WorldObject(ulong id) => _worldObjects.GetValueOrDefault(id);

    /// <summary>Objects sealed until their condition named by UnlockParam is met.</summary>
    public IEnumerable<PWorldCollectObjTable> LockedObjects(CollectUnlockType type, ulong param) =>
        _lockedObjects.GetValueOrDefault((type, param)) ?? [];

    public IReadOnlyList<PWorldCollectObjTable> WorldObjects(ulong blockId) =>
        _worldObjectsByBlock.GetValueOrDefault(blockId) ?? [];

    public TaskCollection? TaskCollection(ulong id) => _taskCollections.GetValueOrDefault(id);

    public IReadOnlyCollection<TaskCollection> TaskCollections => _taskCollections.Values;

    public bool IsTaskCollectionReward(uint type, uint task, ulong step, uint item) => _taskCollections.Values.Any(collection =>
        collection.TaskType == type && collection.TaskId == task && collection.CoversStep(step)
        && _collections[collection.TemplateId].DropId.Any(drop =>
            _serverDrops.Exists(drop) ? _serverDrops.DropIdsOf(item).Contains(drop)
                : _drops.TryGetValue(drop, out var grants) && grants.Any(grant => grant.ItemId == item && grant.Count > 0)));

    /// <summary>"a,b,c" as rounded integers, or null when the text does not hold three numbers.</summary>
    private static (int A, int B, int C)? Triple(string text)
    {
        var parts = text.Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length != 3)
            return null;

        var values = new int[3];

        for (var i = 0; i < 3; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                return null;

            values[i] = (int)MathF.Round(value);
        }

        return (values[0], values[1], values[2]);
    }

    public uint RewardLimitGroup(uint collectionId) =>
        _collections.GetValueOrDefault(collectionId)?.RewardLimitId ?? 0;

    public RefreshPeriod Respawn(uint collectionId) =>
        _collections.GetValueOrDefault(collectionId) is { } row ? _limits.PeriodById(row.RefreshConfigId) : RefreshPeriod.None;

    public bool AutoDestroys(uint collectionId) =>
        _collections.GetValueOrDefault(collectionId)?.AutoDestroy ?? false;

    /// <summary>Interaction radius in centimetres. Uses UnlockCollectionRange when unset.</summary>
    public int Radius(uint collectionId, int fallback) =>
        _collections.GetValueOrDefault(collectionId) is { Radius: > 0 } row ? (int)row.Radius : fallback;

    public IReadOnlyList<CollectionSpawnEntry> SpawnGroup(uint collectionDropId, uint groupId) =>
        _spawnGroups.GetValueOrDefault((collectionDropId, groupId)) ?? [];
}
