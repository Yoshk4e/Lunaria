using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record NewbieTaskState(uint Id, ulong Progress, bool Claimed);

public sealed record NewbieSave
{
    public IReadOnlyList<NewbieTaskState> Tasks { get; init; } = [];
    public IReadOnlyList<uint> ClaimedStages { get; init; } = [];
}

public sealed partial class NewbieManager(NewbieAssets assets) : TrackedObject
{
    private NewbieSave __tracked_state = new();
    [Tracked] private partial NewbieSave _state { get; set; }
    public NewbieSave Save => _state;
    private NewbieTaskState State(uint id) => _state.Tasks.FirstOrDefault(row => row.Id == id) ?? new(id, 0, false);
    public bool StageClaimed(uint id) => _state.ClaimedStages.Contains(id);

    public bool StageUnlocked(uint id) =>
        assets.Stages.Contains(id) && (assets.PreviousStage(id) is not {} previous || StageClaimed(previous));

    public NewbieInfo TaskData(uint id)
    {
        var state = State(id);

        return new() {
            NewbieId = id, Progress = state.Progress, IsFinish = state.Progress >= assets.Task(id)!.NeedCount, IsReward = state.Claimed
        };
    }

    public SCNewbieGetDataResponse Query() => new() {
        Newbies = { assets.Tasks.Select(row => TaskData(row.Id)) },
        Stages = {
            assets.Stages.Select(id => new NewbieStageInfo { StageId = id, IsUnlocked = StageUnlocked(id), IsReward = StageClaimed(id) })
        }
    };

    public void Refresh(Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress)
    {
        var next = assets.Tasks.Select(row => State(row.Id) with {
            Progress = Math.Max(State(row.Id).Progress, Math.Min(row.NeedCount, progress(row.SubType, row.Args)))
        }).ToArray();
        if (!_state.Tasks.SequenceEqual(next)) _state = _state with { Tasks = next };
    }

    public int CheckTaskClaim(uint id) => assets.Task(id) is not {} task ? (int)EnmTextCode.EnmTextInvalidArgs
        : !StageUnlocked(task.StageId) ? (int)EnmTextCode.EnmTextNewbieStageNotUnlocked
        : State(id).Claimed ? (int)EnmTextCode.EnmTextNewbieEventRewardAlreadyClaimed
        : !TaskData(id).IsFinish ? (int)EnmTextCode.EnmTextNewbieNotFinished : 0;

    public int CheckStageClaim(uint id) => !assets.Stages.Contains(id) ? (int)EnmTextCode.EnmTextInvalidArgs
        : !StageUnlocked(id) ? (int)EnmTextCode.EnmTextNewbieStageNotUnlocked
        : StageClaimed(id) ? (int)EnmTextCode.EnmTextNewbieRewardAlreadyClaimed
        : assets.Tasks.Any(row => row.StageId == id && !State(row.Id).Claimed) ? (int)EnmTextCode.EnmTextNewbieStageNotCompleted : 0;

    public void ClaimTask(uint id) => _state = _state with {
        Tasks = _state.Tasks.Where(row => row.Id != id).Append(State(id) with { Claimed = true }).OrderBy(row => row.Id).ToArray()
    };

    public void ClaimStage(uint id) => _state = _state with { ClaimedStages = _state.ClaimedStages.Append(id).Order().ToArray() };

    public void Load(NewbieSave state)
    {
        if (state.Tasks.Count > (int)EnmSizeLimit.MaxNewbieLen || state.Tasks.Select(row => row.Id).Distinct().Count() != state.Tasks.Count
                                                               || state.ClaimedStages.Distinct().Count() != state.ClaimedStages.Count
                                                               || state.Tasks.Any(row => assets.Task(row.Id) is not {} task ||
                                                                                         row.Progress > task.NeedCount
                                                                                         || row.Claimed && (row.Progress < task.NeedCount ||
                                                                                             assets.PreviousStage(task.StageId) is
                                                                                                 {} previous &&
                                                                                             !state.ClaimedStages.Contains(previous)))
                                                               || state.ClaimedStages.Any(id => !assets.Stages.Contains(id)
                                                                   || assets.Tasks.Any(task =>
                                                                       task.StageId == id && !state.Tasks.Any(row =>
                                                                           row.Id == task.Id && row.Claimed))))
            throw new InvalidDataException("Invalid saved newbie journey progress or claims");

        _state = state;
        AcceptLoadedState();
    }
}
