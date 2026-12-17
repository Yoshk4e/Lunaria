using System.Collections.Immutable;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class CaseManager
{
    public SCCaseCluePut PutClues(IReadOnlyList<ClueStatus> clues, DateTimeOffset now)
    {
        if (clues.Count == 0 || clues.Count > (int)EnmSizeLimit.MaxCluesLen || clues.Select(clue => clue.ClueId).Distinct().Count() != clues.Count)
            return PlacementResponse((int)EnmTextCode.EnmTextWrongParam);
        var id = assets.Cases.Clue(clues[0].ClueId)?.CaseId ?? 0;
        if (!_states.TryGetValue(id, out var state) || clues.Any(clue => !state.Clues.ContainsKey(clue.ClueId)))
            return PlacementResponse((int)EnmTextCode.EnmTextCaseClueNotExist);
        var placements = state.Clues;
        var changed = new List<ulong>();
        foreach (var clue in clues)
            placements = placements.SetItem(clue.ClueId, placements[clue.ClueId] with { OnSlot = false });
        foreach (var request in clues)
        {
            var stage = assets.Cases.Candidates(id, state.FinishedPhase).FirstOrDefault(next => assets.Cases.StageClues(next).Contains(request.ClueId));
            var node = request.NodeId == 0 ? assets.Cases.NodeFor(request.ClueId, stage) : request.NodeId;
            var original = state.Clues[request.ClueId];
            if (original.OnSlot && (request.NodeId == 0 || original.NodeId == node))
            {
                if (placements.Values.Any(clue => clue.OnSlot && clue.NodeId == original.NodeId))
                    return PlacementResponse((int)EnmTextCode.EnmTextCaseClueNodeConflict, state);
                placements = placements.SetItem(request.ClueId, original);
                continue;
            }
            if (state.Path.Any(completed => assets.Cases.StageClues(completed).Contains(request.ClueId)))
                return PlacementResponse((int)EnmTextCode.EnmTextCaseClueCannotUnput, state);
            if (!assets.Cases.HasNode(id, node)) return PlacementResponse((int)EnmTextCode.EnmTextWrongParam, state);
            if (placements.Values.Any(clue => clue.OnSlot && clue.NodeId == node))
                return PlacementResponse((int)EnmTextCode.EnmTextCaseClueNodeConflict, state);
            placements = placements.SetItem(request.ClueId, placements[request.ClueId] with { OnSlot = true, NodeId = node, Deduced = DeducedByDefault(state) });
            changed.Add(request.ClueId);
        }
        _states[id] = state with { Clues = placements };
        if (!DeducedByDefault(state)) ResetGroupDeduction(id, changed);
        AdvanceAutomatic(id, now);
        Notify(id);
        return PlacementResponse(0, _states[id], clues.Select(clue => _states[id].Clues[clue.ClueId]));
    }

    private static SCCaseCluePut PlacementResponse(int code, CaseState? state = null, IEnumerable<CaseClueState>? clues = null) => new() {
        Result = code, CaseId = state?.CaseId ?? 0, FinishedPhase = state?.FinishedPhase ?? 0,
        Clues = { clues?.Select(clue => clue.ToProto()) ?? [] }
    };

    private void ResetGroupDeduction(uint id, IEnumerable<ulong> placed)
    {
        var state = _states[id];
        foreach (var clue in placed.SelectMany(assets.Cases.ClueGroup).Distinct())
            if (state.Clues.TryGetValue(clue, out var owned))
                state = state with { Clues = state.Clues.SetItem(clue, owned with { Deduced = false }) };
        _states[id] = state;
    }

    public SCCaseClueUnPutRsp Unput(ulong id)
    {
        var response = new SCCaseClueUnPutRsp { ClueId = id };
        var caseId = assets.Cases.Clue(id)?.CaseId ?? 0;
        response.CaseId = caseId;
        if (!_states.TryGetValue(caseId, out var state) || !state.Clues.TryGetValue(id, out var clue))
            response.Result = (int)EnmTextCode.EnmTextCaseClueNotExist;
        else if (!clue.OnSlot) response.Result = (int)EnmTextCode.EnmTextCaseClueNotPut;
        else if (state.Path.Any(stage => assets.Cases.StageClues(stage).Contains(id)))
            response.Result = (int)EnmTextCode.EnmTextCaseClueCannotUnput;
        else
        {
            _states[caseId] = state with { Clues = state.Clues.SetItem(id, clue with { OnSlot = false, NodeId = 0, Deduced = false }) };
            Notify(caseId);
        }
        return response;
    }

    public SCCaseClueDeduceRsp Deduce(IReadOnlyList<ulong> clues, DateTimeOffset now)
    {
        var accepted = new List<ulong>();
        uint acceptedCase = 0;
        if (clues.Count > (int)EnmSizeLimit.MaxCluesLen)
            return DeductionResponse((int)EnmTextCode.EnmTextWrongParam, 0, []);
        foreach (var id in clues.Distinct())
        {
            var caseId = assets.Cases.Clue(id)?.CaseId ?? 0;
            if (!_states.TryGetValue(caseId, out var state) || !state.Clues.TryGetValue(id, out var clue)
                || !clue.OnSlot || acceptedCase != 0 && acceptedCase != caseId) continue;
            acceptedCase = caseId;
            accepted.Add(id);
            _states[caseId] = state with { Clues = state.Clues.SetItem(id, clue with { Deduced = true }) };
        }
        if (accepted.Count > 0)
        {
            AdvanceAutomatic(acceptedCase, now);
            Notify(acceptedCase);
        }
        var code = accepted.Count > 0 ? 0 : (int)EnmTextCode.EnmTextCaseClueNotExist;
        return DeductionResponse(code, acceptedCase, accepted);
    }

    private static SCCaseClueDeduceRsp DeductionResponse(int code, uint id, IEnumerable<ulong> clues) => new() {
        Result = code, CaseId = id, ClueIds = { clues }
    };
}
