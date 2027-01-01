using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum UnlockCombine : uint { And = 1, Or = 2 }
public sealed record EventRequirement(GlobalEventSub SubType, ulong Count, IReadOnlyList<string> Args);

public sealed class UnlockAssets
{
    private readonly FrozenDictionary<uint, PUnlockConditionTable> _conditions;
    private readonly FrozenDictionary<uint, GlobalEventFinishRow> _events;
    private readonly FrozenDictionary<uint, PointRangeEvent> _pointRanges;
    private readonly FrozenDictionary<uint, PUnlockFeatureTable> _features;
    private readonly FrozenDictionary<uint, IReadOnlyList<uint>> _featuresBySystem;
    private readonly FrozenDictionary<uint, uint> _defaultUnlock;
    private readonly FrozenSet<GlobalEventSub> _clientEvents;
    private readonly FrozenSet<string> _keys;
    private readonly IReadOnlyList<EventRequirement> _requirements;
    private readonly FrozenDictionary<GlobalEventSub, IReadOnlyList<EventRequirement>> _requirementsByType;
    private readonly FrozenDictionary<(GlobalEventSub Type, string Argument), IReadOnlyList<EventRequirement>> _requirementsByArgument;
    private readonly FrozenDictionary<GlobalEventSub, IReadOnlyList<EventRequirement>> _countEvents;
    private readonly IReadOnlyList<WantedRoomClearRule> _wantedRoomClearRules;

    public UnlockAssets(IReadOnlyDictionary<string, PUnlockConditionTable> conditions,
        IReadOnlyDictionary<string, PUnlockFeatureTable> features, IReadOnlyDictionary<string, CSystemIDTable> systems,
        IEnumerable<GlobalEventFinishRow> events, IEnumerable<PGlobalEventTable> eventTypes,
        IEnumerable<EventRequirement> additionalRequirements)
    {
        _conditions = conditions.Values.ToFrozenDictionary(row => row.Id);
        _features = features.Values.ToFrozenDictionary(row => row.Id);
        _featuresBySystem = _features.Values.GroupBy(row => row.ClientSystemType)
            .ToFrozenDictionary(group => group.Key, group => (IReadOnlyList<uint>)Array.AsReadOnly(group.Select(row => row.Id).ToArray()));
        var catalogue = new Dictionary<uint, GlobalEventFinishRow>();
        foreach (var row in events)
        {
            if (catalogue.TryGetValue(row.Id, out var old) && (old.SubType != row.SubType || old.NeedCount != row.NeedCount
                    || !old.Args.Select(Normalize).SequenceEqual(row.Args.Select(Normalize))))
                throw new ResourceException("P_GlobalEventFinish", $"conflicting event {row.Id}");
            catalogue[row.Id] = row;
        }
        _events = catalogue.ToFrozenDictionary();
        _pointRanges = _events.Values.OfType<PGlobalEventFinishUnlock>().Where(row => row.SubType == GlobalEventSub.PointRange)
            .ToFrozenDictionary(row => row.Id, PointRangeEvent.Read);
        foreach (var condition in _conditions.Values)
        {
            if (condition.UnlockType != (uint)UnlockCombine.And && condition.UnlockType != (uint)UnlockCombine.Or
                || condition.FinishEvents.Any(id => !_events.ContainsKey(id)))
                throw new ResourceException("P_UnlockConditionTable.json", $"invalid condition {condition.Id}");
        }
        _defaultUnlock = systems.Values.GroupBy(row => row.SystemFunctionType)
            .ToFrozenDictionary(group => group.Key, group => group.First().DefaultUnlock);
        _clientEvents = eventTypes.Where(row => row.ClientJudge).Select(row => row.SubType).ToFrozenSet();
        _requirements = _events.Values.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args))
            .Concat(_features.Values.SelectMany(Requirements)).Concat(additionalRequirements)
            .DistinctBy(rule => Key(rule.SubType, rule.Args)).ToArray();
        _keys = _requirements.Select(rule => Key(rule.SubType, rule.Args)).ToFrozenSet();
        _requirementsByType = _requirements.GroupBy(rule => rule.SubType)
            .ToFrozenDictionary(group => group.Key, group => (IReadOnlyList<EventRequirement>)Array.AsReadOnly(group.ToArray()));
        _requirementsByArgument = IndexArguments(_requirements);
        _countEvents = _requirements.Where(rule => rule.Args.Count == 0 || rule.Args.Count == 1 && Normalize(rule.Args[0]) == "0")
            .GroupBy(rule => rule.SubType)
            .ToFrozenDictionary(group => group.Key, group => (IReadOnlyList<EventRequirement>)Array.AsReadOnly(group.ToArray()));
        BattleDamageRules = _requirements.Where(rule => rule.SubType is GlobalEventSub.CharacterDamageTotal or GlobalEventSub.BattleDamageReach)
            .Select(BattleDamageRule.Read).ToArray();
        WantedGemKindRules = _requirements.Where(rule => rule.SubType == GlobalEventSub.WantedGemKind)
            .Select(WantedGemKindRule.Read).ToArray();
        _wantedRoomClearRules = _requirements.Where(rule => rule.SubType == GlobalEventSub.WantedEventFinish)
            .Select(WantedRoomClearRule.Read).ToArray();
    }

    public IReadOnlyList<BattleDamageRule> BattleDamageRules { get; }
    public IReadOnlyList<WantedGemKindRule> WantedGemKindRules { get; }
    public IReadOnlyList<uint> Conditions => _conditions.Keys.Order().ToArray();
    public IReadOnlyList<uint> Features => _features.Keys.Order().ToArray();
    public IEnumerable<uint> RedPointFeatures => _features.Values.Where(row => row.NeedRedDot).Select(row => row.Id);
    public IReadOnlyList<uint> Systems => _defaultUnlock.Keys.Concat(_features.Values.Select(row => row.ClientSystemType)).Distinct().Order().ToArray();
    public bool HasCondition(uint id) => id == 0 || _conditions.ContainsKey(id);
    public bool HasFeature(uint id) => _features.ContainsKey(id);
    public bool ClientCanReport(GlobalEventSub type) => _clientEvents.Contains(type);
    public bool HasCounter(GlobalEventSub type, IReadOnlyList<string> args) => _keys.Contains(Key(type, args));
    public bool IsConditionMet(uint id, Func<uint, bool> isFinished) => id == 0 || _conditions.TryGetValue(id, out var rule)
        && (rule.UnlockType == (uint)UnlockCombine.Or ? rule.FinishEvents.Any(isFinished) : rule.FinishEvents.All(isFinished));
    public bool IsEventMet(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress) =>
        _events.TryGetValue(id, out var row) && progress(row.SubType, row.Args) >= row.NeedCount;
    public bool IsFeatureMet(uint id, Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress) =>
        _features.TryGetValue(id, out var row) && Requirements(row).All(rule => progress(rule.SubType, rule.Args) >= rule.Count);
    public bool IsUnlocked(uint system, Func<uint, bool> featureMet)
    {
        return _featuresBySystem.TryGetValue(system, out var features) ?
            features.All(featureMet) : _defaultUnlock.GetValueOrDefault(system) == 1;
    }

    private static FrozenDictionary<(GlobalEventSub Type, string Argument), IReadOnlyList<EventRequirement>> IndexArguments(
        IEnumerable<EventRequirement> requirements) => requirements
        .SelectMany(rule => rule.Args.Select(Normalize).Distinct().Select(argument => new { Key = (rule.SubType, argument), Rule = rule }))
        .GroupBy(entry => entry.Key)
        .ToFrozenDictionary(group => group.Key,
            group => (IReadOnlyList<EventRequirement>)Array.AsReadOnly(group.Select(entry => entry.Rule).ToArray()));

    private static IEnumerable<EventRequirement> Requirements(PUnlockFeatureTable row)
    {
        if (row.SubType1 != 0) yield return new(row.SubType1, row.NeedCount1, row.Args1);
        if (row.SubType2 != 0) yield return new(row.SubType2, row.NeedCount2, row.Args2);
        if (row.SubType3 != 0) yield return new(row.SubType3, row.NeedCount3, row.Args3);
    }

    public static string Normalize(string value) => decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        ? number.ToString("G29", CultureInfo.InvariantCulture) : value.Trim();
    public static string Key(GlobalEventSub type, IReadOnlyList<string> args) =>
        JsonSerializer.Serialize(new { Type = type, Args = args.Select(Normalize) });
    public static IReadOnlyList<ulong> NumericArgs(IEnumerable<string> args) => args.SelectMany(value => value.Split(','))
        .Select(Normalize).Select(value => ulong.Parse(value, CultureInfo.InvariantCulture)).Distinct().ToArray();
    public IReadOnlyList<EventRequirement> EventsOfSubType(GlobalEventSub type) => _requirementsByType.GetValueOrDefault(type) ?? [];
    public IReadOnlyList<EventRequirement> ArgEvents(GlobalEventSub type, ulong arg) =>
        _requirementsByArgument.GetValueOrDefault((type, arg.ToString(CultureInfo.InvariantCulture))) ?? [];
    public IReadOnlyList<EventRequirement> CountEvents(GlobalEventSub type) => _countEvents.GetValueOrDefault(type) ?? [];
    public IReadOnlyList<EventRequirement> WantedRoomClearEvents(WantedModeType mode, uint eventId) => _wantedRoomClearRules
        .Where(rule => rule.Mode == mode && rule.RoomEvents.Contains(eventId)).Select(rule => rule.Event).ToArray();

    /// <summary>Rules about casting skills: the characters that count (0 for anyone), then the skill types or skill IDs.</summary>
    public static bool MatchesSkill(EventRequirement rule, ulong character, ulong skill)
    {
        if (rule.Args.Count != 2) return false;
        var characters = NumericArgs([rule.Args[0]]);
        return (characters.Contains(0UL) || characters.Contains(character)) && NumericArgs([rule.Args[1]]).Contains(skill);
    }
    public IReadOnlyList<EventRequirement> StepEvents(ulong id) => ArgEvents(GlobalEventSub.TaskStep, id);
    public IReadOnlyList<EventRequirement> TaskEvents(uint id) => ArgEvents(GlobalEventSub.Task, id);
    public IReadOnlyList<EventRequirement> LoginEvents() => EventsOfSubType(GlobalEventSub.PlayerLogin);
    public IReadOnlyList<EventRequirement> MotiveTypeEvents(uint id) => ArgEvents(GlobalEventSub.AddMotiveType, id);
    public IReadOnlyList<EventRequirement> MotiveRareEvents(uint id) => ArgEvents(GlobalEventSub.AddMotiveRare, id);
    public static ulong? FirstNumericArg(EventRequirement rule) => rule.Args.Select(Normalize)
        .Select(value => ulong.TryParse(value, out var number) ? (ulong?)number : null).FirstOrDefault(number => number > 0);
    public GlobalEventFinishRow? Event(uint id) => _events.GetValueOrDefault(id);
    public PointRangeEvent? PointRange(uint id) => _pointRanges.GetValueOrDefault(id);
}
