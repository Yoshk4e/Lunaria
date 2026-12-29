using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Progression;

public sealed partial class GlobalEventManager(UnlockAssets assets) : TrackedObject
{
    private readonly TrackedDictionary<string, GlobalEventCounter> __tracked_counters = [];
    [Tracked]
    private partial TrackedDictionary<string, GlobalEventCounter> _counters { get; }
    private readonly TrackedSet<uint> __tracked_readFeatures = [];
    [Tracked]
    private partial TrackedSet<uint> _readFeatures { get; }

    public GlobalEventSave Save => new(_counters.Values.ToArray(), _readFeatures.Order().ToArray());

    public void Load(GlobalEventSave? saved)
    {
        _counters.Clear();
        _readFeatures.Clear();
        foreach (var row in saved?.Counters ?? [])
            if (assets.HasCounter(row.SubType, row.Args)) _counters[UnlockAssets.Key(row.SubType, row.Args)] = row;
        foreach (var id in saved?.ReadFeatures ?? [])
            if (assets.HasFeature(id)) _readFeatures.Add(id);
        AcceptLoadedState();
    }

    public ulong Value(GlobalEventSub type, IReadOnlyList<string> args) =>
        _counters.GetValueOrDefault(UnlockAssets.Key(type, args))?.Value ?? 0;

    public void Record(GlobalEventSub type, IReadOnlyList<string> args, ulong count)
    {
        if (assets.HasCounter(type, args)) SetAtLeast(type, args, SaturatingAdd(Value(type, args), count));
    }

    public void SetAtLeast(GlobalEventSub type, IReadOnlyList<string> args, ulong value)
    {
        if (!assets.HasCounter(type, args) || value <= Value(type, args)) return;
        _counters[UnlockAssets.Key(type, args)] = new GlobalEventCounter(type, args.Select(UnlockAssets.Normalize).ToArray(), value);
    }

    public bool ConditionMet(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) =>
        assets.IsConditionMet(id, eventId => assets.IsEventMet(eventId, (type, args) => Progress(type, args, current, [])));

    public bool FeatureMet(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) => FeatureMet(id, current, []);

    public ulong Progress(GlobalEventSub type, IReadOnlyList<string> args,
        Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) => Progress(type, args, current, []);

    private bool FeatureMet(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> current, HashSet<uint> visiting)
    {
        if (!visiting.Add(id)) throw new ResourceException("P_UnlockFeatureTable.json", $"cyclic feature dependency {id}");
        var met = assets.IsFeatureMet(id, (type, args) => Progress(type, args, current, visiting));
        visiting.Remove(id);
        return met;
    }

    private ulong Progress(GlobalEventSub type, IReadOnlyList<string> args,
        Func<GlobalEventSub, IReadOnlyList<string>, ulong> current, HashSet<uint> visiting)
    {
        if (type == GlobalEventSub.UnlockFeature)
            return (ulong)UnlockAssets.NumericArgs(args).Count(feature => feature <= uint.MaxValue && FeatureMet((uint)feature, current, visiting));
        var recorded = Value(type, args);
        // Keep fractional damage in the saved counter when progress is split across reports.
        if (type == GlobalEventSub.CharacterDamageTotal) recorded /= BattleDamageRule.UnitsPerPoint;
        return Math.Max(recorded, current(type, args));
    }

    public IReadOnlyList<uint> Conditions(Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) =>
        assets.Conditions.Where(id => ConditionMet(id, current)).ToArray();
    public IReadOnlyList<UnlockFeatureData> Features(Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) =>
        assets.Features.Where(id => FeatureMet(id, current)).Select(id => new UnlockFeatureData { FeatureId = id, IsRead = _readFeatures.Contains(id) }).ToArray();
    public bool SystemUnlocked(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) =>
        assets.IsUnlocked(id, feature => FeatureMet(feature, current));
    public IReadOnlyList<uint> Systems(Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) =>
        assets.Systems.Where(id => SystemUnlocked(id, current)).ToArray();
    public SCUnlockDataGet Query(Func<GlobalEventSub, IReadOnlyList<string>, ulong> current) => new() {
        Result = 0, UnlockConditionList = { Conditions(current) }, UnlockFeatureList = { Features(current) }
    };

    public int ReadFeature(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> current)
    {
        if (!assets.HasFeature(id)) return (int)EnmTextCode.EnmTextWrongParam;
        if (!FeatureMet(id, current)) return (int)EnmTextCode.EnmTextNotUnlock;
        _readFeatures.Add(id);
        return 0;
    }

    private static ulong SaturatingAdd(ulong value, ulong count) => ulong.MaxValue - value < count ? ulong.MaxValue : value + count;
}
