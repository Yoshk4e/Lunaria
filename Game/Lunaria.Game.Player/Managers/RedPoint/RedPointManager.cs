using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record DynamicRedPointState(uint Id, IReadOnlyList<ulong> BusinessIds);

public sealed partial class RedPointManager : TrackedObject
{
    private readonly TrackedSet<uint> __tracked_static = [];
    [Tracked] private partial TrackedSet<uint> _static { get; }
    private readonly TrackedSortedDictionary<uint, DynamicRedPointState> __tracked_dynamic = [];
    [Tracked] private partial TrackedSortedDictionary<uint, DynamicRedPointState> _dynamic { get; }

    public IReadOnlyCollection<uint> Static => _static;
    public IReadOnlyCollection<DynamicRedPointState> Dynamic => _dynamic.Values.ToArray();

    public void Load(IEnumerable<uint> staticIds, IEnumerable<DynamicRedPointState> dynamicIds)
    {
        _static.Clear();
        _dynamic.Clear();
        foreach (var id in staticIds) _static.Add(id);
        foreach (var state in dynamicIds) _dynamic[state.Id] = state;
        AcceptLoadedState();
    }

    public SCRedPointList Query() => new() {
        StaticRedPointList = { _static.Order() },
        DynamicRedPointList = { _dynamic.Values.Select(ToData) }
    };

    public SCRedPointMarkRead MarkRead(CSRedPointMarkRead request)
    {
        var reply = new SCRedPointMarkRead();

        foreach (var id in request.MarkStaticReadList.Distinct())
            if (_static.Remove(id))
                reply.UpdatedStaticReadList.Add(id);

        foreach (var entry in request.MarkDynamicReadList.GroupBy(entry => entry.RedPointId))
        {
            if (!_dynamic.TryGetValue(entry.Key, out var current)) continue;

            var removed = current.BusinessIds.Intersect(entry.SelectMany(value => value.BussinessIds)).ToArray();
            if (removed.Length == 0) continue;

            var remaining = current.BusinessIds.Except(removed).ToArray();

            if (remaining.Length == 0) _dynamic.Remove(entry.Key);
            else _dynamic[entry.Key] = current with { BusinessIds = remaining };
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

    private static DynamicRedPointData ToData(DynamicRedPointState state) => new() {
        RedPointId = state.Id, BussinessIds = { state.BusinessIds }
    };
}
