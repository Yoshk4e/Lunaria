using System.Collections.Immutable;
using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class CaseManager(GameData assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, CaseState> __tracked_states = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, CaseState> _states { get; }
    [Untracked]
    private readonly Queue<IMessage> _notifications = new();
    [Untracked]
    private readonly Queue<uint> _tasks = new();

    public IReadOnlyDictionary<uint, CaseState> States => _states;
    public IReadOnlyList<uint> Finished => _states.Values.Where(IsFinished).Select(state => state.CaseId).ToArray();
    public bool IsProcessing(uint id) => _states.ContainsKey(id);
    public bool IsStageFinished(ulong id) => assets.Cases.Stage(id) is { } stage
        && _states.TryGetValue(stage.CaseId, out var state) && state.Path.Contains((uint)id);
    private bool IsFinished(CaseState state) => state.EndingPhases.Any(id => assets.Cases.Stage(id)?.EndingType == CaseEndingType.Real)
        || assets.Cases.Get(state.CaseId)?.MultiEnding == 0 && state.FinishedPhase != 0 && assets.Cases.Stage(state.FinishedPhase)?.NextStageList.Count == 0;

    public void Load(IEnumerable<CaseState> saved)
    {
        _states.Clear();
        _notifications.Clear();
        _tasks.Clear();
        foreach (var state in saved)
            if (assets.Cases.CaseExists(state.CaseId)) _states[state.CaseId] = state;
        AcceptLoadedState();
    }

    public IReadOnlyList<IMessage> DrainNotifications()
    {
        var result = _notifications.ToArray();
        _notifications.Clear();
        return result;
    }

    public IReadOnlyList<uint> DrainTasks()
    {
        var result = _tasks.ToArray();
        _tasks.Clear();
        return result;
    }

    public SCCaseData ToCaseData() => new() {
        ProcessingCase = { _states.Values.Where(state => !state.Hidden).Select(state => state.ToProto()) },
        FinishedCase = { Finished.Select(id => (ulong)id) }
    };

    public int HideCase(uint id)
    {
        if (!assets.Cases.CaseExists(id)) return (int)EnmTextCode.EnmTextCaseNotExist;
        if (_states.TryGetValue(id, out var state) && !state.Hidden)
        {
            _states[id] = state with { Hidden = true };
            _notifications.Enqueue(new SCCaseHideNtf { CaseId = id });
        }
        return 0;
    }

    public bool OpenCase(uint id, DateTimeOffset now)
    {
        if (!assets.Cases.CaseExists(id)) return false;
        if (_states.TryGetValue(id, out var previous) && !previous.Hidden) return false;
        var state = previous is not null ? previous with { Hidden = false }
            : new CaseState { CaseId = id, Evidence = assets.Cases.Evidence(id).Select(row => row.Id).ToImmutableSortedSet() };
        _states[id] = state;
        _notifications.Enqueue(new SCCaseReceiveNtf { CaseId = id, ClueStatus = { state.Clues.Values.Select(clue => clue.ToProto()) }, EvidenceIds = { state.Evidence } });
        AdvanceAutomatic(id, now);
        return true;
    }

    public bool GiveClue(ulong id, DateTimeOffset now)
    {
        if (assets.Cases.Clue(id) is not { } clue) return false;
        if (!_states.ContainsKey(clue.CaseId) && clue.AutoUnlockCase != 0) OpenCase(clue.CaseId, now);
        if (!_states.TryGetValue(clue.CaseId, out var state)) return false;
        if (state.Clues.ContainsKey(id)) return true;
        var gained = new CaseClueState(id, checked((ulong)now.ToUnixTimeSeconds()), false, 0, DeducedByDefault(state));
        _states[state.CaseId] = state with { Clues = state.Clues.Add(id, gained) };
        _notifications.Enqueue(new SCCaseNewClueNtf { ClueId = id, GainTime = gained.GainTime });
        if (clue.CluePutType == CaseCluePutType.Auto) PutClues([gained.ToProto()], now);
        return true;
    }

    public bool GiveEvidence(ulong id)
    {
        if (assets.Cases.Evidence(id) is not { } row || !_states.TryGetValue(row.CaseId, out var state)) return false;
        if (state.Evidence.Contains(id)) return true;
        _states[state.CaseId] = state with { Evidence = state.Evidence.Add(id) };
        _notifications.Enqueue(new SCCaseNewEvidenceNtf { EvidenceId = id });
        return true;
    }

    public int DecryptEvidence(ulong id)
    {
        if (assets.Cases.Evidence(id) is not { } row || !_states.TryGetValue(row.CaseId, out var state) || !state.Evidence.Contains(id))
            return (int)EnmTextCode.EnmTextCaseEvidenceNotExist;
        _states[state.CaseId] = state with { DecryptedEvidence = state.DecryptedEvidence.Add(id) };
        Notify(state.CaseId);
        return 0;
    }

    private bool DeducedByDefault(CaseState state) => assets.Cases.Get(state.CaseId)?.MultiEnding == 0
        || !assets.Cases.Get(state.CaseId)!.SaveStage.Any(state.Path.Contains);

    private void Notify(uint id) => _notifications.Enqueue(new SCCaseUpdateNtf {
        ProcessingCase = _states[id].ToProto(), ReminderInfo = new CaseReminder {
            IsReminder = assets.Cases.Stage(_states[id].FinishedPhase)?.Reminder is > 0,
            ReminderPhase = _states[id].FinishedPhase
        }
    });
}
