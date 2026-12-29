using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class AchievementManager(AchievementAssets assets) : TrackedObject
{
    private readonly TrackedDictionary<uint, AchievementState> __tracked_achievements = [];
    [Tracked]
    private partial TrackedDictionary<uint, AchievementState> _achievements { get; }
    private readonly TrackedDictionary<uint, AchievementGroupState> __tracked_groups = [];
    [Tracked]
    private partial TrackedDictionary<uint, AchievementGroupState> _groups { get; }

    public AchievementSave Save => new(_achievements.Values.OrderBy(row => row.Id).ToArray(),
        _groups.Values.OrderBy(row => row.Id).ToArray());

    public IEnumerable<ulong> UnclaimedRedPointSources() =>
        _achievements.Values.Where(row => ClaimCode(row.Id, group: false) == 0).Select(row => (ulong)row.Id << 1)
            .Concat(_groups.Values.Where(row => ClaimCode(row.Id, group: true) == 0).Select(row => ((ulong)row.Id << 1) | 1));

    public void Load(AchievementSave? saved)
    {
        _achievements.Clear();
        _groups.Clear();
        foreach (var state in saved?.Achievements ?? [])
            if (assets.Get(state.Id) is { } row)
                _achievements[state.Id] = state with { Progress = Math.Min(state.Progress, row.ProgressTarget) };
        foreach (var state in saved?.Groups ?? [])
            if (assets.HasGroup(state.Id)) _groups[state.Id] = state;
        AcceptLoadedState();
    }

    public IReadOnlyList<SCAchievementCompleteNotify> Reconcile(
        Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress, DateTimeOffset now)
    {
        var completed = new List<SCAchievementCompleteNotify>();
        var timestamp = checked((ulong)now.ToUnixTimeMilliseconds());
        foreach (var row in assets.All)
        {
            var previous = _achievements.GetValueOrDefault(row.Id) ?? new AchievementState(row.Id, 0, 0, false);
            if (previous.FinishTime != 0) continue;
            var target = row.ProgressTarget;
            var value = Math.Min(target, Math.Max(previous.Progress, progress(row.SubType, row.Args)));
            var state = previous with { Progress = value, FinishTime = value >= target ? timestamp : 0 };
            if (state != previous) _achievements[row.Id] = state;
            if (state.FinishTime != 0)
                completed.Add(new SCAchievementCompleteNotify { AchievementId = row.Id, Progress = value, FinishTime = state.FinishTime });
        }
        ReconcileGroups();
        return completed;
    }

    private void ReconcileGroups()
    {
        foreach (var id in assets.Groups)
        {
            if (_groups.ContainsKey(id)) continue;
            var members = assets.Members(id).Select(member => _achievements.GetValueOrDefault(member)).ToArray();
            if (members.Length > 0 && members.All(member => member is { FinishTime: > 0 }))
                _groups[id] = new AchievementGroupState(id, members.Max(member => member!.FinishTime), false);
        }
    }

    public AchievementData ToAchievementData() => new() {
        AchievementList = { assets.All.Select(row => {
            var state = _achievements.GetValueOrDefault(row.Id);
            return new Msg.Achievement { AchievementId = row.Id, Progress = state?.Progress ?? 0,
                FinishTime = state?.FinishTime ?? 0, IsRewarded = state?.IsRewarded ?? false };
        }) },
        AchievementGroupList = { assets.Groups.Select(id => {
            var state = _groups.GetValueOrDefault(id);
            return new AchievementGroup { AchievementGroupId = id, FinishTime = state?.FinishTime ?? 0,
                IsRewarded = state?.IsRewarded ?? false };
        }) }
    };
}
