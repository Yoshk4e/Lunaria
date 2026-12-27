using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record DynamicRedPointState(uint Id, IReadOnlyList<ulong> BusinessIds);

// Server IDs from DataEnumTypeConfig.RedDotConfigType.
public enum ServerRedPoint : uint
{
    UnlockFeature = 1001,
    Mail = 2002,
    Achievement = 2004,
    Warrant = 2017,
    NewBagItem = 3004,
    LevelReward = 28001
}

public sealed partial class RedPointManager : TrackedObject
{
    private readonly TrackedSet<uint> __tracked_static = [];
    [Tracked] private partial TrackedSet<uint> _static { get; }
    private readonly TrackedSortedDictionary<uint, DynamicRedPointState> __tracked_dynamic = [];
    [Tracked] private partial TrackedSortedDictionary<uint, DynamicRedPointState> _dynamic { get; }
    private readonly TrackedSortedDictionary<uint, DynamicRedPointState> __tracked_acknowledged = [];
    [Tracked] private partial TrackedSortedDictionary<uint, DynamicRedPointState> _acknowledged { get; }
    [Untracked] private readonly Dictionary<uint, ulong[]> _sources = [];
    [Untracked] private SCRedPointList? _advertised;

    public IReadOnlyCollection<uint> Static => _static;
    public IReadOnlyCollection<DynamicRedPointState> Dynamic => _dynamic.Values.ToArray();
    public IReadOnlyCollection<DynamicRedPointState> Acknowledged => _acknowledged.Values.ToArray();
    public bool HasAdvertised => _advertised is not null;

    public void Load(IEnumerable<uint> staticIds, IEnumerable<DynamicRedPointState> dynamicIds,
        IEnumerable<DynamicRedPointState>? acknowledged = null)
    {
        _static.Clear();
        _dynamic.Clear();
        _acknowledged.Clear();
        _sources.Clear();
        _advertised = null;
        foreach (var id in staticIds) _static.Add(id);
        foreach (var state in dynamicIds) _dynamic[state.Id] = state;
        foreach (var state in acknowledged ?? []) _acknowledged[state.Id] = state;
        AcceptLoadedState();
    }

    public SCRedPointList Query() => _advertised = Snapshot();

    private SCRedPointList Snapshot() => new() {
        StaticRedPointList = { _static.Order() },
        DynamicRedPointList = { _dynamic.Values.Select(ToData) }
    };

    public SCRedPointMarkRead MarkRead(CSRedPointMarkRead request)
    {
        var reply = new SCRedPointMarkRead();

        foreach (var id in request.MarkStaticReadList.Distinct())
        {
            if (!_static.Remove(id)) continue;
            if (_sources.TryGetValue(id, out var businessIds)) SetEntries(_acknowledged, id, businessIds);
            reply.UpdatedStaticReadList.Add(id);
        }

        foreach (var entry in request.MarkDynamicReadList.GroupBy(entry => entry.RedPointId))
        {
            if (!_dynamic.TryGetValue(entry.Key, out var current)) continue;

            var removed = current.BusinessIds.Intersect(entry.SelectMany(value => value.BussinessIds)).ToArray();
            if (removed.Length == 0) continue;

            var remaining = current.BusinessIds.Except(removed).ToArray();

            if (remaining.Length == 0) _dynamic.Remove(entry.Key);
            else _dynamic[entry.Key] = current with { BusinessIds = remaining };

            if (_sources.ContainsKey(entry.Key))
            {
                var acknowledged = _acknowledged.GetValueOrDefault(entry.Key)?.BusinessIds ?? [];
                SetEntries(_acknowledged, entry.Key, acknowledged.Concat(removed).Distinct().Order().ToArray());
            }
            reply.UpdatedDynamicReadList.Add(ToData(new(entry.Key, removed)));
        }
        return reply;
    }

    public void Add(uint id) => _static.Add(id);

    public void Add(uint id, IEnumerable<ulong> businessIds)
    {
        var current = _dynamic.GetValueOrDefault(id)?.BusinessIds ?? [];
        var combined = current.Concat(businessIds).Distinct().Order().ToArray();
        if (combined.Length > 0) _dynamic[id] = new(id, combined);
    }

    public void SyncStatic(ServerRedPoint point, IEnumerable<ulong> sources)
    {
        var id = (uint)point;
        if (Unacknowledged(id, sources).Length > 0) _static.Add(id);
        else _static.Remove(id);
    }

    public void SyncDynamic(ServerRedPoint point, IEnumerable<ulong> sources)
    {
        var id = (uint)point;
        SetEntries(_dynamic, id, Unacknowledged(id, sources));
    }

    public void SetDynamic(ServerRedPoint point, IEnumerable<ulong> unread) =>
        SetEntries(_dynamic, (uint)point, unread.Distinct().Order().ToArray());

    private ulong[] Unacknowledged(uint id, IEnumerable<ulong> sources)
    {
        var current = sources.Distinct().Order().ToArray();
        _sources[id] = current;

        var acknowledged = _acknowledged.GetValueOrDefault(id)?.BusinessIds ?? [];
        var retained = current.Intersect(acknowledged).ToArray();
        SetEntries(_acknowledged, id, retained);
        return current.Except(retained).ToArray();
    }

    private static void SetEntries(TrackedSortedDictionary<uint, DynamicRedPointState> entries, uint id, ulong[] businessIds)
    {
        if (businessIds.Length == 0) entries.Remove(id);
        else if (!entries.TryGetValue(id, out var existing) || !existing.BusinessIds.SequenceEqual(businessIds))
            entries[id] = new(id, businessIds);
    }

    public IEnumerable<SCRedPointUpdateNotify> DrainNotifications()
    {
        if (_advertised is not {} previous) yield break;
        var current = Snapshot();
        _advertised = current;
        if (current.Equals(previous)) yield break;

        var removed = Difference(previous, current, EnmRedPointChangeNotifyType.EnmRpCntRemove);
        var added = Difference(current, previous, EnmRedPointChangeNotifyType.EnmRpCntAdd);
        if (removed.UpdatedStaticRedPointList.Count + removed.UpdatedDynamicRedPointList.Count > 0) yield return removed;
        if (added.UpdatedStaticRedPointList.Count + added.UpdatedDynamicRedPointList.Count > 0) yield return added;
    }

    private static SCRedPointUpdateNotify Difference(SCRedPointList source, SCRedPointList other, EnmRedPointChangeNotifyType type)
    {
        var update = new SCRedPointUpdateNotify {
            NotifyType = type, UpdatedStaticRedPointList = { source.StaticRedPointList.Except(other.StaticRedPointList) }
        };
        var otherDynamic = other.DynamicRedPointList.ToDictionary(row => row.RedPointId);
        foreach (var row in source.DynamicRedPointList)
        {
            var oldIds = otherDynamic.GetValueOrDefault(row.RedPointId)?.BussinessIds;
            var changed = row.BussinessIds.Except(oldIds ?? []).ToArray();
            if (changed.Length > 0) update.UpdatedDynamicRedPointList.Add(ToData(new(row.RedPointId, changed)));
        }
        return update;
    }

    private static DynamicRedPointData ToData(DynamicRedPointState state) => new() {
        RedPointId = state.Id, BussinessIds = { state.BusinessIds }
    };
}
