using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed record TaskActivationState(uint TaskType, uint TaskId, bool IsActivated);
public sealed record TaskVariableState(uint TaskType, uint TaskId, uint VariableId, long Value);

public sealed partial class TaskManager
{
    private readonly TrackedSortedDictionary<(uint Type, uint Variable), TaskVariableState> __tracked_persistentVariables = [];
    [Tracked] private partial TrackedSortedDictionary<(uint Type, uint Variable), TaskVariableState> _persistentVariables { get; }
    private readonly TrackedSortedDictionary<(uint Type, uint Variable), TaskVariableState> __tracked_sessionVariables = [];
    [Tracked] private partial TrackedSortedDictionary<(uint Type, uint Variable), TaskVariableState> _sessionVariables { get; }

    public IReadOnlyList<TaskVariableState> PersistentVariables => _persistentVariables.Values.ToArray();
    public bool IsActivated(uint type, uint task) => _processing.GetValueOrDefault((type, task))?.IsActivated == true;

    public int SetActivation(uint type, uint task, bool activated)
    {
        if (!assets.Tasks.TaskExists(type, task)) return (int)EnmTextCode.EnmTextTaskIdNotFound;
        if (!_processing.TryGetValue((type, task), out var state)) return (int)EnmTextCode.EnmTextTaskNotProcessing;
        if (state.IsActivated == activated) return 0;
        _processing[(type, task)] = state with { IsActivated = activated };
        return 0;
    }

    public int ActivateTask(uint type, uint task)
    {
        if (IsActivated(type, task)) return (int)EnmTextCode.EnmTextTaskAlreadyActivated;
        return SetActivation(type, task, true);
    }

    public int ResetClientTask(uint type, uint task)
    {
        var definition = assets.Tasks.Definition(type, task);
        if (definition is null) return (int)EnmTextCode.EnmTextTaskIdNotFound;
        if (definition.Resettable == 0) return (int)EnmTextCode.EnmTextTaskCannotReset;
        if (!IsProcessing(type, task) && !IsFinished(type, task)) return (int)EnmTextCode.EnmTextTaskNotProcessing;
        if (!IsProcessing(type, task) && ProcessingCount >= MaxProcessing)
            return (int)EnmTextCode.EnmTextTaskReqRepeatedSizeOverLimit;
        ResetTask(type, task);
        return StartTask(type, task) is not null ? 0 : (int)EnmTextCode.EnmTextTaskCannotReset;
    }

    public void LoadActivation(IEnumerable<TaskActivationState> saved)
    {
        foreach (var row in saved)
        {
            if (SetActivation(row.TaskType, row.TaskId, row.IsActivated) != 0)
                throw new InvalidDataException($"Invalid saved activation {row.TaskType}/{row.TaskId}");
        }
    }

    private IEnumerable<LocalVariable> WorkingVariables(uint type, uint task)
    {
        foreach (var variable in assets.Tasks.Variables(type, task))
        {
            var key = (type, variable.Id);
            var value = _sessionVariables.GetValueOrDefault(key)?.Value
                ?? _persistentVariables.GetValueOrDefault(key)?.Value ?? variable.VarValue;
            yield return new LocalVariable { VarId = variable.Id, Value = value };
        }
    }

    public int UpdateVariable(uint type, uint task, uint variable, long value, bool persist)
    {
        var declaration = assets.Tasks.Variable(type, variable);
        if (declaration is null) return (int)EnmTextCode.EnmTextInvalidArgs;
        var owner = assets.Tasks.Definition(type, declaration.TaskId)!;
        var source = assets.Tasks.Definition(type, task);
        if (source is null || task != owner.Id && (owner.TaskGroup == 0 || source.TaskGroup != owner.TaskGroup))
            return (int)EnmTextCode.EnmTextInvalidArgs;
        if (!IsProcessing(type, owner.Id)) return (int)EnmTextCode.EnmTextTaskNotProcessing;
        var key = (type, variable);
        var state = new TaskVariableState(type, owner.Id, variable, value);
        if (persist)
        {
            _persistentVariables[key] = state;
            _sessionVariables.Remove(key);
        } else _sessionVariables[key] = state;
        return 0;
    }

    public void LoadVariables(IEnumerable<TaskVariableState> saved)
    {
        _persistentVariables.Clear();
        _sessionVariables.Clear();
        foreach (var row in saved)
        {
            var declaration = assets.Tasks.Variable(row.TaskType, row.VariableId);
            if (declaration?.TaskId != row.TaskId || _persistentVariables.ContainsKey((row.TaskType, row.VariableId)))
                throw new InvalidDataException($"Invalid saved task variable {row.TaskType}/{row.VariableId}");
            _persistentVariables[(row.TaskType, row.VariableId)] = row;
        }
    }

    private void ClearVariables(uint type, uint task)
    {
        foreach (var variable in assets.Tasks.Variables(type, task))
        {
            _persistentVariables.Remove((type, variable.Id));
            _sessionVariables.Remove((type, variable.Id));
        }
    }
}
