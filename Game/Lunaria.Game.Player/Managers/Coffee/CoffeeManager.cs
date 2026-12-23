using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record CoffeeProgress(uint StageId, uint BestScore, bool Cleared, IReadOnlyList<CoffeeStar> Stars);

public sealed record CoffeeSave
{
    public uint ActiveStage { get; init; }
    public uint ReplayStage { get; init; }
    public uint ReplayCount { get; init; }
    public IReadOnlyList<CoffeeProgress> Stages { get; init; } = [];
}

public sealed partial class CoffeeManager(CoffeeAssets assets) : TrackedObject
{
    private CoffeeSave __tracked_state = new();
    [Tracked] private partial CoffeeSave _state { get; set; }
    public CoffeeSave Save => _state;
    public CoffeeProgress Progress(uint stage) => _state.Stages.FirstOrDefault(row => row.StageId == stage) ?? new(stage, 0, false, []);
    public ulong Completed(uint stage) => stage == 0 ? (ulong)_state.Stages.Count(row => row.Cleared) : Progress(stage).Cleared ? 1UL : 0UL;
    public void Start(uint stage) => _state = _state with { ActiveStage = stage, ReplayStage = 0, ReplayCount = 0 };

    public int CheckFinish(uint stage, uint score, IReadOnlyList<uint> stars)
    {
        if (assets.Stage(stage) is not {} row || _state.ActiveStage != stage) return (int)EnmTextCode.EnmTextParamNotValid;

        // The finish packet reports a score and star indices, with no elapsed time or combo data.
        if (stars.Count > Enum.GetValues<CoffeeStar>().Length || stars.Distinct().Count() != stars.Count ||
            stars.Any(star => !Enum.IsDefined((CoffeeStar)star))
            || row.CoffeeGameMode == CoffeeGameMode.Endless && stars.Count != 0
            || stars.Contains((uint)CoffeeStar.Score) && score < row.Condition1Value)
            return (int)EnmTextCode.EnmTextParamNotValid;

        return 0;
    }

    public IReadOnlyList<CoffeeStar> Finish(uint stage, uint score, IReadOnlyList<uint> stars)
    {
        var previous = Progress(stage);
        var reported = stars.Select(star => (CoffeeStar)star).ToArray();
        var added = reported.Except(previous.Stars).ToArray();
        var count = assets.ReplayCount(stage, score, stars.Count);

        var progress = previous with {
            BestScore = Math.Max(score, previous.BestScore),
            Cleared = previous.Cleared || count > 0,
            Stars = previous.Stars.Union(reported).Order().ToArray()
        };

        _state = _state with {
            ActiveStage = 0,
            ReplayStage = count > 0 ? stage : 0,
            ReplayCount = count,
            Stages = _state.Stages.Where(row => row.StageId != stage).Append(progress).OrderBy(row => row.StageId).ToArray()
        };
        return added;
    }

    public int CheckReplay(uint stage, uint times)
    {
        if (assets.Stage(stage) is null || !Progress(stage).Cleared) return (int)EnmTextCode.EnmTextCoffeeStageNotCleared;

        return times == 0 || _state.ReplayStage != stage || times > _state.ReplayCount ? (int)EnmTextCode.EnmTextCoffeeReplayNoPending : 0;
    }

    // A settlement offers one choice of quantity, not repeated claims against the same result.
    public void ConsumeReplay() => _state = _state with { ReplayStage = 0, ReplayCount = 0 };

    public void Load(CoffeeSave state)
    {
        if (state.Stages.Select(row => row.StageId).Distinct().Count() != state.Stages.Count
            || state.Stages.Any(row =>
                assets.Stage(row.StageId) is null || row.Stars.Any(star => !Enum.IsDefined(star)) ||
                row.Stars.Distinct().Count() != row.Stars.Count)
            || state.ActiveStage != 0 && assets.Stage(state.ActiveStage) is null
            || (state.ReplayStage == 0) != (state.ReplayCount == 0)
            || state.ReplayStage != 0 && (!state.Stages.Any(row => row.StageId == state.ReplayStage && row.Cleared)
                                          || state.ReplayCount > assets.ReplayCount(state.ReplayStage, uint.MaxValue,
                                              Enum.GetValues<CoffeeStar>().Length)))
            throw new InvalidDataException("Invalid saved coffee progress");

        _state = state;
        AcceptLoadedState();
    }
}
