using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record InteriorTaskState(uint Id, uint Progress, bool Claimed);

public sealed record InteriorTaskSave
{
    public IReadOnlyList<InteriorTaskState> Tasks { get; init; } = [];
    public IReadOnlyList<uint> ClaimedChapters { get; init; } = [];
}

public sealed partial class InteriorTaskManager(InteriorTaskAssets assets) : TrackedObject
{
    private InteriorTaskSave __tracked_state = new();
    [Tracked] private partial InteriorTaskSave _state { get; set; }
    public InteriorTaskSave Save => _state;
    private InteriorTaskState State(uint id) => _state.Tasks.FirstOrDefault(row => row.Id == id) ?? new(id, 0, false);

    public CommonTaskData TaskData(uint id)
    {
        var state = State(id);

        return new() {
            TaskId = id, Progress = state.Progress, IsFinished = state.Progress >= assets.Task(id)!.NeedCount, HasClaimed = state.Claimed
        };
    }

    public CommonTaskData ChapterData(uint id)
    {
        var count = checked((uint)assets.Tasks.Count(row => row.ChapterId == id && State(row.Id).Claimed));

        return new() {
            TaskId = id, Progress = count, IsFinished = count >= assets.Chapter(id)!.FinishTaskCount,
            HasClaimed = _state.ClaimedChapters.Contains(id)
        };
    }

    public SCHouseInteriorTaskInfoRsp Query() => new() {
        TaskList = { assets.Tasks.Select(row => TaskData(row.Id)) },
        ChapterList = { assets.Chapters.Select(row => ChapterData(row.ChapterId)) }
    };

    public IReadOnlyList<CommonTaskData> Refresh(Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress)
    {
        var next = assets.Tasks.Select(row => State(row.Id) with {
            Progress = checked((uint)Math.Max(State(row.Id).Progress, Math.Min(row.NeedCount, progress(row.SubType, row.Args))))
        }).ToArray();
        var changed = next.Where(row => row != State(row.Id)).Select(row => row.Id).ToArray();
        if (changed.Length == 0) return [];

        _state = _state with { Tasks = next };
        return changed.Select(TaskData).ToArray();
    }

    public int CheckTaskClaim(uint id) => assets.Task(id) is null ? (int)EnmTextCode.EnmTextInteriorTaskNotFound
        : State(id).Claimed ? (int)EnmTextCode.EnmTextInteriorTaskAlreadyClaimed
        : !TaskData(id).IsFinished ? (int)EnmTextCode.EnmTextInteriorTaskNotFinished : 0;

    public IReadOnlyList<uint> ClaimTasks()
    {
        var ids = assets.Tasks.Where(row => !State(row.Id).Claimed && TaskData(row.Id).IsFinished).Select(row => row.Id).ToHashSet();

        _state = _state with {
            Tasks = assets.Tasks.Select(row => State(row.Id) with { Claimed = State(row.Id).Claimed || ids.Contains(row.Id) }).ToArray()
        };
        return ids.Order().ToArray();
    }

    public int CheckChapterClaim(uint id, uint threshold) => assets.Chapter(id) is not {} chapter ?
        (int)EnmTextCode.EnmTextInteriorChapterNotFound :
        threshold != chapter.FinishTaskCount ?
            (int)EnmTextCode.EnmTextInteriorChapterMilestoneNotFound :
            _state.ClaimedChapters.Contains(id) ?
                (int)EnmTextCode.EnmTextInteriorChapterAlreadyClaimed :
                ChapterData(id).Progress < threshold ?
                    (int)EnmTextCode.EnmTextInteriorChapterProgressNotEnough :
                    0;

    public void ClaimChapter(uint id) => _state = _state with { ClaimedChapters = _state.ClaimedChapters.Append(id).Order().ToArray() };

    public void Load(InteriorTaskSave state)
    {
        if (state.Tasks.Count > (int)EnmSizeLimit.MaxHouseInteriorTaskNum || state.Tasks.Select(row => row.Id).Distinct().Count() !=
                                                                          state.Tasks.Count
                                                                          || state.Tasks.Any(row =>
                                                                              assets.Task(row.Id) is not {} task ||
                                                                              row.Progress > task.NeedCount ||
                                                                              row.Claimed && row.Progress < task.NeedCount)
                                                                          || state.ClaimedChapters.Distinct().Count() !=
                                                                          state.ClaimedChapters.Count
                                                                          || state.ClaimedChapters.Any(id =>
                                                                              assets.Chapter(id) is not {} chapter
                                                                              || state.Tasks.Count(row =>
                                                                                  row.Claimed && assets.Task(row.Id)!.ChapterId == id) <
                                                                              chapter.FinishTaskCount))
            throw new InvalidDataException("Invalid saved interior task progress or claims");

        _state = state;
        AcceptLoadedState();
    }
}
