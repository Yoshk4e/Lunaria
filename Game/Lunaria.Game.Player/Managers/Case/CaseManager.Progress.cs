using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed partial class CaseManager
{
    public ulong Progress(GlobalEventSub type, IReadOnlyList<string> args)
    {
        var ids = UnlockAssets.NumericArgs(args);
        var first = ids.FirstOrDefault();
        return type switch {
            GlobalEventSub.CaseEnding => first <= uint.MaxValue && _states.TryGetValue((uint)first, out var state)
                ? (ulong)(ids.Count == 1 ? state.EndingPhases.Count : ids.Skip(1).Count(stage => stage <= uint.MaxValue && state.EndingPhases.Contains((uint)stage))) : 0,
            GlobalEventSub.CaseStageFinish => (ulong)ids.Count(id => assets.Cases.Stage(id) is { } row
                && _states.TryGetValue(row.CaseId, out var saved) && saved.CompletedStages.Contains((uint)id)),
            GlobalEventSub.CaseUnlockType => (ulong)_states.Values.Count(state => assets.Cases.Get(state.CaseId)?.CaseType == (CaseType)first),
            GlobalEventSub.CaseTypeAnyEnding => (ulong)_states.Values.Count(state => assets.Cases.Get(state.CaseId)?.CaseType == (CaseType)first && state.EndingPhases.Count > 0),
            GlobalEventSub.CaseTypeMultiAnyEnding => (ulong)_states.Values.Count(state => assets.Cases.Get(state.CaseId)?.CaseType == (CaseType)first
                && assets.Cases.Get(state.CaseId)?.MultiEnding != 0 && state.EndingPhases.Count > 0),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "not a case condition")
        };
    }
}
