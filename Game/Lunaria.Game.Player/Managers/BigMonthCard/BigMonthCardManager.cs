using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BigMonthCardEventState(uint Id, uint Progress, bool Claimed);
public sealed record BigMonthCardClaim(uint Level, bool Free, bool Paid);

public sealed record BigMonthCardState
{
    public uint Period { get; init; }
    public EnmBigMonthCardGrade Grade { get; init; }
    public uint Level { get; init; }
    public uint Exp { get; init; }
    public uint DailyExp { get; init; }
    public uint WeeklyExp { get; init; }
    public long Day { get; init; }
    public long Week { get; init; }
    public IReadOnlyList<BigMonthCardEventState> Events { get; init; } = [];
    public IReadOnlyList<BigMonthCardClaim> Claims { get; init; } = [];
}

public sealed record BigMonthCardSave
{
    public IReadOnlyList<BigMonthCardState> Periods { get; init; } = [];
    public bool MonthlyPurchaseRewardClaimed { get; init; }
}

public sealed partial class BigMonthCardManager(BigMonthCardAssets assets) : TrackedObject
{
    private BigMonthCardSave __tracked_state = new();
    [Tracked] private partial BigMonthCardSave _state { get; set; }
    public BigMonthCardSave Save => _state;
    public BigMonthCardState State(uint period) => _state.Periods.FirstOrDefault(row => row.Period == period) ?? new() { Period = period };

    private void Store(BigMonthCardState state) => _state = _state with {
        Periods = _state.Periods.Where(row => row.Period != state.Period).Append(state).OrderBy(row => row.Period).ToArray()
    };

    public void ClaimMonthlyPurchaseReward() => _state = _state with { MonthlyPurchaseRewardClaimed = true };

    private static long Week(DateTimeOffset now)
    {
        var day = GameDay.Start(now);
        return day.AddDays(-((int)day.DayOfWeek + 6) % 7).ToUnixTimeSeconds();
    }

    public void Refresh(DateTimeOffset now)
    {
        if (assets.Active(now) is not {} period) return;

        var state = State(period.Row.Id);
        var day = GameDay.Start(now).ToUnixTimeSeconds();
        var week = Week(now);
        if (day <= state.Day && week <= state.Week) return;

        var events = assets.Events(state.Period).ToDictionary(row => row.Id);

        Store(state with {
            Day = Math.Max(day, state.Day),
            Week = Math.Max(week, state.Week),
            DailyExp = day > state.Day ? 0 : state.DailyExp,
            WeeklyExp = week > state.Week ? 0 : state.WeeklyExp,
            Events = state.Events.Where(row => events[row.Id].EventPeriod switch {
                BigMonthCardEventPeriod.Daily => day <= state.Day,
                BigMonthCardEventPeriod.Weekly => week <= state.Week,
                _ => true
            }).ToArray()
        });
    }

    public void Record(EventRequirement rule, ulong count, DateTimeOffset now, Func<uint, bool> feature)
    {
        Refresh(now);
        if (assets.Active(now) is not {} period) return;

        var state = State(period.Row.Id);

        var matching = assets.Events(state.Period).Where(row => row.SubType == rule.SubType
                                                                && UnlockAssets.Key(row.SubType, row.Args) ==
                                                                UnlockAssets.Key(rule.SubType, rule.Args)
                                                                && IsAvailable(state, row, feature)).ToArray();
        if (matching.Length == 0) return;

        var events = state.Events.ToDictionary(row => row.Id);

        foreach (var row in matching)
        {
            var previous = events.GetValueOrDefault(row.Id) ?? new(row.Id, 0, false);

            events[row.Id] = previous with {
                Progress = checked(previous.Progress + (uint)Math.Min(count, row.NeedCount - previous.Progress))
            };
        }
        Store(state with { Events = events.Values.OrderBy(row => row.Id).ToArray() });
    }

    public void ReconcilePeriod(uint period, Func<GlobalEventSub, IReadOnlyList<string>, ulong> progress, Func<uint, bool> feature)
    {
        var state = State(period);
        var events = state.Events.ToDictionary(row => row.Id);
        var changed = false;

        // Repeatable objectives count actions during the season. Only milestones can use existing progress.
        foreach (var row in assets.Events(period).Where(row => row.EventPeriod == BigMonthCardEventPeriod.Period
                     && row.SubType is (GlobalEventSub.Task or GlobalEventSub.AbyssLayerPassCount or GlobalEventSub.AbyssTotalStar)
                     && IsAvailable(state, row, feature)))
        {
            var previous = events.GetValueOrDefault(row.Id) ?? new(row.Id, 0, false);
            var current = (uint)Math.Min(row.NeedCount, progress(row.SubType, row.Args));
            if (current <= previous.Progress) continue;

            events[row.Id] = previous with { Progress = current };
            changed = true;
        }
        if (changed) Store(state with { Events = events.Values.OrderBy(row => row.Id).ToArray() });
    }

    private static bool IsAvailable(BigMonthCardState state, BigMonthCardEventRow row, Func<uint, bool> feature) =>
        feature(row.PreCondition) && (!row.IsChargeShow || state.Grade != EnmBigMonthCardGrade.None);

    /// <summary>The client lists every event it receives and never marks one as locked, so locked events are left out.</summary>
    public BigMonthCardData Query(uint period, Func<uint, bool> feature)
    {
        var state = State(period);

        return new() {
            Grade = state.Grade, Level = state.Level, Exp = state.Exp, TotalDailyExp = state.DailyExp, TotalWeeklyExp = state.WeeklyExp,
            Rewards = { assets.Levels(period).Select(row => Reward(row, state)) },
            Events = {
                assets.Events(period).Where(row => IsAvailable(state, row, feature))
                    .Select(row => Event(row, state.Events.FirstOrDefault(item => item.Id == row.Id)))
            }
        };
    }

    private static BigMonthCardReward Reward(BigMonthCardLevel row, BigMonthCardState state)
    {
        var claimed = state.Claims.FirstOrDefault(item => item.Level == row.Level);
        var result = new BigMonthCardReward { Level = row.Level };

        if (row.Free.Count > 0)
            result.Slots.Add(new BigMonthCardRewardSlot
                { RewardGrade = EnmBigMonthCardGrade.None, Unlocked = state.Level >= row.Level, Claimed = claimed?.Free == true });

        if (row.Paid.Count > 0)
            result.Slots.Add(new BigMonthCardRewardSlot {
                RewardGrade = EnmBigMonthCardGrade.Paid, Unlocked = state.Level >= row.Level && state.Grade != EnmBigMonthCardGrade.None,
                Claimed = claimed?.Paid == true
            });
        return result;
    }

    private static BigMonthCardEvent Event(BigMonthCardEventRow row, BigMonthCardEventState? state) => new() {
        Cfg = new() {
            Id = row.Id, EventPeriod = (uint)row.EventPeriod, SubType = (uint)row.SubType, NeedCount = row.NeedCount,
            Args = { row.Args.Select(Google.Protobuf.ByteString.CopyFromUtf8) }, AddExp = row.AddExp, IsChargeShow = row.IsChargeShow,
            PreCondition = row.PreCondition, JumpId = row.JumpId, SortWeight = row.SortWeight
        },
        Progress = state?.Progress ?? 0, Claimed = state?.Claimed == true
    };
}
