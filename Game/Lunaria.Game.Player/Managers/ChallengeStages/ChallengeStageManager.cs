using System.Globalization;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record ChallengeLevelState(uint Id, uint BestScore, IReadOnlyList<uint> Stars);
public sealed record ChallengeLastLevel(uint Activity, uint Level);

public sealed record ChallengeStageSave
{
    public ChallengeLastLevel? Active { get; init; }
    public IReadOnlyList<ChallengeLastLevel> LastLevels { get; init; } = [];
    public IReadOnlyList<ChallengeLevelState> Levels { get; init; } = [];
    public IReadOnlyList<uint> Claims { get; init; } = [];
}

public sealed partial class ChallengeStageManager(ChallengeStageAssets assets) : TrackedObject
{
    private ChallengeStageSave __tracked_state = new();
    [Tracked] private partial ChallengeStageSave _state { get; set; }
    public ChallengeStageSave Save => _state;
    private ChallengeLevelState State(uint id) => _state.Levels.FirstOrDefault(row => row.Id == id) ?? new(id, 0, []);

    private bool Completed(PChallengeStageActivityReward reward) => reward.Type switch {
        ChallengeRewardType.AllLevelPassed => reward.LevelIdList.All(id => State(id).Stars.Count > 0),
        ChallengeRewardType.TotalScore => reward.LevelIdList.Aggregate(0UL, (sum, id) => sum + State(id).BestScore) >=
                                          uint.Parse(reward.Param1, CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException("Unsupported challenge reward type")
    };

    public SCChallengeStageDataRsp Query(uint activity) => new() {
        ActivityId = activity,
        LastLevelId = _state.LastLevels.FirstOrDefault(row => row.Activity == activity)?.Level ?? 0,
        LevelDatas = {
            assets.Levels(activity).Select(row => new ChallengeStageLevelData {
                LevelId = row.Id, BestScore = State(row.Id).BestScore,
                IndexStar = { State(row.Id).Stars }, UnlockTime = checked((ulong)(assets.UnlockTime(row)?.ToUnixTimeSeconds() ?? 0))
            })
        },
        RewardStates = {
            assets.Rewards.Where(row => row.ActivityId == activity).Select(row => new ChallengeStageRewardInfo {
                RewardId = row.Id, IsCompleted = Completed(row), HasClaimed = _state.Claims.Contains(row.Id)
            })
        }
    };

    public int Start(uint activity, uint level, DateTimeOffset now)
    {
        if (assets.Level(level) is not {} row || row.ActivityId != activity) return (int)EnmTextCode.EnmTextInvalidArgs;

        if (assets.UnlockTime(row) is {} unlock && now < unlock || row.PreLevelId != 0 && State(row.PreLevelId).Stars.Count == 0)
            return (int)EnmTextCode.EnmTextNotUnlock;
        if (assets.Config(activity)?.ClientSettle != true) return (int)EnmTextCode.EnmTextNotUnlock;

        _state = _state with {
            Active = new(activity, level),
            LastLevels = _state.LastLevels.Where(saved => saved.Activity != activity).Append(new(activity, level)).ToArray()
        };
        return 0;
    }

    public SCChallengeStageFinishLevelRsp Finish(uint activity, uint level, uint score)
    {
        if (_state.Active != new ChallengeLastLevel(activity, level)) return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var old = State(level);
        var stars = assets.Stars(assets.Level(level)!, score);

        var best = !_state.Levels.Any(row => row.Id == level) ||
                   (assets.Config(activity)!.SaveMinValue ? score < old.BestScore : score > old.BestScore);
        var next = new ChallengeLevelState(level, best ? score : old.BestScore, old.Stars.Union(stars).Order().ToArray());

        _state = _state with {
            Active = null, Levels = _state.Levels.Where(row => row.Id != level).Append(next).OrderBy(row => row.Id).ToArray()
        };
        return new() { ActivityId = activity, LevelId = level, IndexStar = { stars }, IsNewBest = best };
    }

    public IReadOnlyList<uint> Claimable(uint activity) => assets.Rewards.Where(row => row.ActivityId == activity
                                                                                       && !_state.Claims.Contains(row.Id) && Completed(row))
        .Select(row => row.Id).ToArray();

    public void Claim(IReadOnlyList<uint> ids) => _state = _state with { Claims = _state.Claims.Concat(ids).Order().ToArray() };

    public void Load(ChallengeStageSave state)
    {
        if (state.Levels.Select(row => row.Id).Distinct().Count() != state.Levels.Count
            || state.Levels.Any(row =>
                assets.Level(row.Id) is null || row.Stars.Any(star => star is < 1 or > 3) || row.Stars.Distinct().Count() != row.Stars.Count)
            || state.Claims.Distinct().Count() != state.Claims.Count || state.Claims.Any(id => !assets.Rewards.Any(row => row.Id == id))
            || state.LastLevels.Select(row => row.Activity).Distinct().Count() != state.LastLevels.Count
            || state.LastLevels.Any(row => assets.Level(row.Level)?.ActivityId != row.Activity)
            || state.Active is {} active && assets.Level(active.Level)?.ActivityId != active.Activity)
            throw new InvalidDataException("Invalid saved challenge activity state");

        _state = state;
        AcceptLoadedState();
    }
}
