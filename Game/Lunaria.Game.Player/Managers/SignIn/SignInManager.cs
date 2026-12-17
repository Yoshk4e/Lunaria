using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record SignInClaim(SCSignInActivityReward Response, IReadOnlyList<ItemGrant> Items);

public sealed partial class SignInManager(SignInAssets assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, SignInCalendarState> __tracked_calendars = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, SignInCalendarState> _calendars { get; }
    private uint __trackedAttendanceDays;
    [Tracked]
    public partial uint AttendanceDays { get; private set; }
    private long? __trackedLastAttendanceDay;
    [Tracked]
    public partial long? LastAttendanceDay { get; private set; }

    public SignInSave Save => new(_calendars.Values.ToArray(), AttendanceDays, LastAttendanceDay);

    public void Load(SignInSave? saved)
    {
        _calendars.Clear();
        AttendanceDays = saved?.AttendanceDays ?? 0;
        LastAttendanceDay = saved?.LastAttendanceDay;
        foreach (var row in saved?.Calendars ?? [])
        {
            if (!assets.Contains(row.ActivityId)) continue;
            var signed = Math.Min(row.SignedDays, (uint)assets.Days(row.ActivityId).Count);
            _calendars[row.ActivityId] = row with { SignedDays = signed, ClaimedThrough = Math.Min(row.ClaimedThrough, signed) };
        }
        AcceptLoadedState();
    }

    public IReadOnlyList<uint> Attend(Func<uint, bool> eligible, DateTimeOffset now)
    {
        var day = GameDay.Start(now).ToUnixTimeSeconds();
        if (LastAttendanceDay is { } last && day < last) return [];
        if (LastAttendanceDay is null || day > LastAttendanceDay)
        {
            if (AttendanceDays < uint.MaxValue) AttendanceDays++;
            LastAttendanceDay = day;
        }
        var changed = new List<uint>();
        foreach (var id in assets.ActivityIds.Where(eligible))
        {
            var current = _calendars.GetValueOrDefault(id);
            if (current is not null && day <= current.LastAttendanceDay) continue;
            var signed = Math.Min((current?.SignedDays ?? 0) + 1, (uint)assets.Days(id).Count);
            _calendars[id] = new SignInCalendarState(id, signed, current?.ClaimedThrough ?? 0, day);
            if (signed != current?.SignedDays) changed.Add(id);
        }
        return changed;
    }

    public bool IsComplete(uint id) => assets.Contains(id) && _calendars.GetValueOrDefault(id)?.ClaimedThrough == assets.Days(id).Count;
    public bool HasClaimableDay(uint id) => _calendars.TryGetValue(id, out var state) && state.SignedDays > state.ClaimedThrough;

    public SignInActivityData Data(uint id) => new() {
        ActivityId = id,
        SigninDatas = { assets.Days(id).Select(day => new DaySignInData {
            Day = day, IsSignedIn = day <= (_calendars.GetValueOrDefault(id)?.SignedDays ?? 0),
            HasClaimed = day <= (_calendars.GetValueOrDefault(id)?.ClaimedThrough ?? 0)
        }) },
        RewardConfs = { assets.Days(id).Select(day => new DayRewardConf {
            Day = day, Items = { assets.Items(id, day).Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        }) }
    };

    public SignInClaim Claim(uint id)
    {
        if (!assets.Contains(id)) return Response((int)EnmTextCode.EnmTextSigninActivityIdInvalid, id, 0, []);
        if (!_calendars.TryGetValue(id, out var state) || state.SignedDays <= state.ClaimedThrough)
            return Response((int)EnmTextCode.EnmTextSigninActivityCannotClaimReward, id, state?.ClaimedThrough ?? 0, []);
        var items = assets.Days(id).Where(day => day > state.ClaimedThrough && day <= state.SignedDays)
            .SelectMany(day => assets.Items(id, day)).GroupBy(item => item.ItemId)
            .Select(group => new ItemGrant(group.Key, checked((uint)group.Aggregate(0UL, (sum, item) => sum + item.Count)))).ToArray();
        _calendars[id] = state with { ClaimedThrough = state.SignedDays };
        return Response(0, id, state.SignedDays, items);
    }

    public static SignInClaim Response(int result, uint id, uint day, IReadOnlyList<ItemGrant> items) => new(new SCSignInActivityReward {
        Result = result, ActivityId = id, Day = day,
        RewardItems = { items.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
    }, items);
}
