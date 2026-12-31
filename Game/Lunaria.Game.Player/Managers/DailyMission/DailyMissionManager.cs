using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record DailyMissionState(uint MissionId, uint Progress, bool Claimed)
{
    public DailyMissionItem ToProto() => new() { MissionId = MissionId, Progress = Progress, IsClaimed = Claimed };
}

public sealed partial class DailyMissionManager(DailyMissionAssets assets, TimeProvider? timeProvider = null) : TrackedObject
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly TrackedDictionary<uint, DailyMissionState> __tracked_missions = [];
    [Tracked]
    private partial TrackedDictionary<uint, DailyMissionState> _missions { get; }
    private readonly TrackedSet<uint> __tracked_claimedRewards = [];
    [Tracked]
    private partial TrackedSet<uint> _claimedRewards { get; }
    private DateTimeOffset __tracked_dayAnchor = DateTimeOffset.UnixEpoch;
    [Tracked]
    private partial DateTimeOffset _dayAnchor { get; set; }

    public DateTimeOffset DayAnchor => _dayAnchor;
    public IReadOnlyDictionary<uint, DailyMissionState> Missions => _missions;
    public IReadOnlyCollection<uint> ClaimedRewards => _claimedRewards;
    public uint ActivePoint => checked((uint)_missions.Values.Where(state => state.Claimed)
        .Aggregate(0UL, (points, state) => points + assets.Mission(state.MissionId)!.ActivePoint));

    public void Load(long anchor, IEnumerable<DailyMissionState> saved, IEnumerable<uint> claimedRewards)
    {
        _missions.Clear();
        _claimedRewards.Clear();
        _dayAnchor = DateTimeOffset.FromUnixTimeSeconds(anchor);
        foreach (var state in saved)
        {
            if (assets.Mission(state.MissionId) is not { } row) continue;
            var progress = (uint)Math.Min(state.Progress, row.NeedCount);
            _missions[state.MissionId] = state with { Progress = progress, Claimed = state.Claimed && progress >= row.NeedCount };
        }
        foreach (var id in claimedRewards)
            if (assets.Rewards.Any(row => row.Id == id)) _claimedRewards.Add(id);
        AcceptLoadedState();
    }

    public DailyMissionData ToDailyMissionData(DateTimeOffset? now = null)
    {
        AdvanceTime(now ?? _time.GetUtcNow());
        return new DailyMissionData {
            ActivePoint = ActivePoint,
            MissionListData = new DailyMissionListData { MissionItems = { assets.Missions.Select(row => State(row.Id).ToProto()) } },
            RewardData = RewardData()
        };
    }

    public bool Record(GlobalEventSub type, IReadOnlyList<string> args, ulong count)
    {
        var changed = AdvanceTime(_time.GetUtcNow());
        foreach (var mission in assets.ForEvent(type, args))
        {
            var state = State(mission.Id);
            var remaining = mission.NeedCount - state.Progress;
            var progress = (uint)(state.Progress + Math.Min(count, remaining));
            if (progress == state.Progress) continue;
            _missions[mission.Id] = state with { Progress = progress };
            changed = true;
        }
        return changed;
    }

    public SCDailyMissionActivePointClaim ClaimActivePoints()
    {
        AdvanceTime(_time.GetUtcNow());
        var claimed = new List<DailyMissionItem>();
        foreach (var row in assets.Missions)
        {
            var state = State(row.Id);
            if (state.Claimed || state.Progress < row.NeedCount) continue;
            state = state with { Claimed = true };
            _missions[row.Id] = state;
            claimed.Add(state.ToProto());
        }
        return new SCDailyMissionActivePointClaim { Result = 0, ActivePoint = ActivePoint, MissionItems = { claimed } };
    }

    public IReadOnlyList<PDailyMissionRewardTable> ClaimRewards()
    {
        AdvanceTime(_time.GetUtcNow());
        var rewards = assets.Rewards.Where(row => row.NeedActivePoint <= ActivePoint && !_claimedRewards.Contains(row.Id)).ToArray();
        foreach (var row in rewards) _claimedRewards.Add(row.Id);
        return rewards;
    }

    // The client clears the Agenda mark under the same rule: finished missions stop counting once the points are full.
    public IEnumerable<ulong> UnclaimedRedPointSources()
    {
        var points = ActivePoint;
        var day = (ulong)_dayAnchor.ToUnixTimeSeconds() << 32;
        var rewards = assets.Rewards.Where(row => row.NeedActivePoint <= points && !_claimedRewards.Contains(row.Id))
            .Select(row => day | row.Id * 2);
        if (points >= assets.Rewards[^1].NeedActivePoint) return rewards;
        return rewards.Concat(_missions.Values
            .Where(state => !state.Claimed && state.Progress >= assets.Mission(state.MissionId)!.NeedCount)
            .Select(state => day | (state.MissionId * 2 + 1)));
    }

    public DailyMissionRewardData RewardData() => new() { ClaimedRewardids = { _claimedRewards.Order() } };
    private DailyMissionState State(uint id) => _missions.GetValueOrDefault(id) ?? new DailyMissionState(id, 0, false);

    public bool AdvanceTime(DateTimeOffset now)
    {
        var boundary = GameDay.Start(now);
        if (boundary <= _dayAnchor) return false;
        _dayAnchor = boundary;
        _missions.Clear();
        _claimedRewards.Clear();
        return true;
    }
}
