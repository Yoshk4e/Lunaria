using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class TaskAcceptanceAssets
{
    private readonly Dictionary<(uint Type, uint Task), PTaskAcceptTable> _tasks;
    private readonly Dictionary<uint, IReadOnlyList<PTaskAcceptTable>> _tasksByCondition;
    private readonly Dictionary<uint, PTaskAcceptCond> _conditions;
    private readonly Dictionary<TaskAcceptConditionType, PTaskAcceptCondType> _types;
    private readonly Dictionary<uint, DateTimeOffset> _times = [];

    internal TaskAcceptanceAssets(GameData data)
    {
        _tasks = data.PTaskAcceptTable.Values.ToDictionary(row => (row.TaskType, row.TaskId));
        _conditions = data.PTaskAcceptCond.Values.ToDictionary(row => row.Id);
        _types = data.PTaskAcceptCondType.Values.ToDictionary(row => row.ConditionType);
        if (_tasks.Count == 0 || _types.Count == 0) throw new ResourceException("P_TaskAcceptTable.json", "empty acceptance catalog");

        foreach (var row in _conditions.Values) ValidateCondition(row, data);

        foreach (var row in _tasks.Values)
        {
            if (!data.Tasks.TaskExists(row.TaskType, row.TaskId) || data.Tasks.FirstStep(row.TaskType, row.TaskId) == 0
                                                                 || row.UnlockConditionId != 0 &&
                                                                 (!_conditions.ContainsKey(row.UnlockConditionId) ||
                                                                  ClientReport(row.UnlockConditionId))
                                                                 || row.AcceptConditionIdList.Distinct().Count() !=
                                                                 row.AcceptConditionIdList.Count
                                                                 || row.AcceptConditionIdList.Any(id => !_conditions.ContainsKey(id)))
                throw new ResourceException("P_TaskAcceptTable.json", $"invalid acceptance rule {row.Id}");
        }

        All = Array.AsReadOnly(_tasks.Values.OrderBy(row => row.TaskType).ThenBy(row => row.TaskId).ToArray());
        _tasksByCondition = All.SelectMany(rule => rule.AcceptConditionIdList.Select(id => new { Condition = id, Rule = rule }))
            .GroupBy(entry => entry.Condition)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<PTaskAcceptTable>)Array.AsReadOnly(group.Select(entry => entry.Rule).ToArray()));
    }

    public IReadOnlyList<PTaskAcceptTable> All { get; }
    public IReadOnlyList<PTaskAcceptTable> TasksForCondition(uint condition) => _tasksByCondition.GetValueOrDefault(condition) ?? [];
    public PTaskAcceptTable? Get(uint type, uint task) => _tasks.GetValueOrDefault((type, task));
    public PTaskAcceptCond? Condition(uint id) => _conditions.GetValueOrDefault(id);
    public bool ClientReport(uint id) => _types[_conditions[id].ConditionType].ClientReport == 1;
    public bool NeedReset(uint id) => _types[_conditions[id].ConditionType].NeedReset == 1;
    public DateTimeOffset Time(uint id) => _times[id];

    private void ValidateCondition(PTaskAcceptCond row, GameData data)
    {
        var args = row.ConditionParams;
        var valid = Enum.IsDefined(row.ConditionType) && _types.ContainsKey(row.ConditionType);

        valid &= row.ConditionType switch {
            TaskAcceptConditionType.PlayerArrivePosition => args.Count == 4 && args.All(Numeric),
            TaskAcceptConditionType.NpcState => args.Count > 0,
            TaskAcceptConditionType.PlayScenario or TaskAcceptConditionType.PlayerTeamLevel => args.Count == 1 && Unsigned(args[0]),
            TaskAcceptConditionType.PlayerTaskFinish => args.Count == 2 && args.All(Unsigned)
                                                                        && data.Tasks.TaskExists(
                                                                            uint.Parse(args[0], CultureInfo.InvariantCulture),
                                                                            uint.Parse(args[1], CultureInfo.InvariantCulture)),
            TaskAcceptConditionType.UnlockCondition => args.Count == 1 && Unsigned(args[0])
                                                                       && data.Unlocks.HasCondition(uint.Parse(args[0],
                                                                           CultureInfo.InvariantCulture)),
            TaskAcceptConditionType.ServerTime => ReadTime(row),
            _ => false
        };
        if (!valid) throw new ResourceException("P_TaskAcceptCond.json", $"invalid condition {row.Id}");
    }

    private bool ReadTime(PTaskAcceptCond row)
    {
        if (row.ConditionParams.Count != 1 || !double.TryParse(row.ConditionParams[0], NumberStyles.Float,
                CultureInfo.InvariantCulture, out var serial) || !double.IsFinite(serial)) return false;

        try
        {
            // Native numeric dates are Excel serials; evaluate the wall-clock date in the advertised server zone.
            _times[row.Id] = new DateTimeOffset(DateTime.FromOADate(serial), TimeSpan.FromSeconds(GameDay.TimeZoneOffsetSeconds));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool Numeric(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                                                 double.IsFinite(number);

    private static bool Unsigned(string value) => uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);
}
