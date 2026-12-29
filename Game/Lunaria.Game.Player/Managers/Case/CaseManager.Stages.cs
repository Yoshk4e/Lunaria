using System.Collections.Immutable;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class CaseManager
{
    public bool HasStageCluesReady(CaseState state) => assets.Cases.Candidates(state.CaseId, state.FinishedPhase).Any(stage => {
        var clues = assets.Cases.StageClues(stage);
        return clues.Count > 0 && clues.All(state.Clues.ContainsKey) && clues.Any(id => !state.Clues[id].Deduced);
    });

    private bool StageReady(CaseState state, uint stage) => assets.Cases.StageClues(stage).All(id =>
        state.Clues.TryGetValue(id, out var clue) && clue.OnSlot && clue.Deduced && clue.NodeId == assets.Cases.NodeFor(id, stage));

    private void AdvanceAutomatic(uint id, DateTimeOffset now)
    {
        while (true)
        {
            var state = _states[id];
            var next = assets.Cases.Candidates(id, state.FinishedPhase).FirstOrDefault(stage =>
                assets.Cases.Stage(stage)!.StageAdvanceType is CaseStageAdvanceType.Auto or CaseStageAdvanceType.AutoClue
                    && StageReady(state, stage)
                || assets.Cases.Stage(stage)!.StageAdvanceType == CaseStageAdvanceType.Task && state.CompletedStages.Contains(stage));
            if (next == 0) break;
            FinishStage(id, next, now);
        }
    }

    private void FinishStage(uint id, uint stageId, DateTimeOffset now)
    {
        var state = _states[id];
        var stage = assets.Cases.Stage(stageId)!;
        var first = !state.CompletedStages.Contains(stageId);
        _states[id] = state with {
            Path = state.Path.Add(stageId),
            CompletedStages = state.CompletedStages.Add(stageId),
            EndingPhases = stage.EndingType == CaseEndingType.None ? state.EndingPhases : state.EndingPhases.Add(stageId)
        };
        foreach (var clue in stage.GiveClueIdList) GiveClue(clue, now);
        if (first)
            foreach (var task in assets.Cases.QuestsAfter(stageId)) _tasks.Enqueue(task);
        Notify(id);
    }

    public int AdvanceTaskStage(uint id, uint stage, DateTimeOffset now)
    {
        if (!_states.TryGetValue(id, out var state)) return (int)EnmTextCode.EnmTextCaseNotExist;
        if (assets.Cases.Stage(stage) is not { } row || row.CaseId != id) return (int)EnmTextCode.EnmTextCaseStageNotFound;
        if (state.Path.Contains(stage)) return 0;
        if (row.StageAdvanceType != CaseStageAdvanceType.Task || !assets.Cases.Candidates(id, state.FinishedPhase).Contains(stage))
            return (int)EnmTextCode.EnmTextCaseStageConfInvalid;
        FinishStage(id, stage, now);
        AdvanceAutomatic(id, now);
        return 0;
    }

    public SCCasePublishRsp Publish(ulong id, DateTimeOffset now)
    {
        var response = new SCCasePublishRsp { CaseId = id };
        if (id > uint.MaxValue || !_states.TryGetValue((uint)id, out var state))
            response.Result = (int)EnmTextCode.EnmTextCaseNotExist;
        else
        {
            var stage = assets.Cases.Candidates(state.CaseId, state.FinishedPhase).FirstOrDefault(next =>
                assets.Cases.Stage(next)!.StageAdvanceType == CaseStageAdvanceType.Publish && StageReady(state, next));
            if (stage == 0 && state.PublishedPhases.Contains(state.FinishedPhase))
            {
                response.AlreadyPublished = true;
                response.PublishPhase = state.FinishedPhase;
            } else if (stage == 0) response.Result = (int)EnmTextCode.EnmTextCaseCannotPublish;
            else
            {
                response.AlreadyPublished = state.PublishedPhases.Contains(stage);
                response.PublishPhase = stage;
                _states[state.CaseId] = state with { PublishedPhases = state.PublishedPhases.Add(stage) };
                FinishStage(state.CaseId, stage, now);
                AdvanceAutomatic(state.CaseId, now);
            }
        }
        return response;
    }

    public SCCaseBackRsp Back(ulong id, EnmCaseBackType type)
    {
        var response = new SCCaseBackRsp { BackType = type };
        if (id > uint.MaxValue || !_states.TryGetValue((uint)id, out var state))
            response.Result = (int)EnmTextCode.EnmTextCaseNotExist;
        else
        {
            var config = assets.Cases.Get(id)!;
            var checkpoint = state.Path.Reverse().FirstOrDefault(config.SaveStage.Contains);
            var ended = state.Path.Any(stage => assets.Cases.Stage(stage)!.EndingType != CaseEndingType.None);
            var expected = ended ? EnmCaseBackType.Traceback : EnmCaseBackType.Rollback;
            if (config.MultiEnding == 0 || checkpoint == 0 || type != expected || !ended && assets.Cases.BoardLocked(state.FinishedPhase))
                response.Result = (int)EnmTextCode.EnmTextCaseCannotBack;
            else
            {
                var path = state.Path.Take(state.Path.IndexOf(checkpoint) + 1).ToImmutableArray();
                var retained = path.SelectMany(stage => assets.Cases.StageClues(stage)).ToHashSet();
                var clues = state.Clues.ToImmutableSortedDictionary(pair => pair.Key, pair => retained.Contains(pair.Key) ? pair.Value
                    : pair.Value with { OnSlot = false, NodeId = 0, Deduced = false });
                _states[state.CaseId] = state with { Path = path, Clues = clues };
                response.ProcessingCase = _states[state.CaseId].ToProto();
                Notify(state.CaseId);
            }
        }
        return response;
    }
}
