using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BigMonthCardRewardClaim(int Result, IReadOnlyList<uint> Levels, IReadOnlyList<ItemGrant> Items);

public sealed partial class BigMonthCardManager
{
    private sealed record RewardSelection(BigMonthCardRewardClaim Result, IReadOnlyList<BigMonthCardClaim> Claims);

    public int CheckLevels(uint period, uint count) => count == 0 ? (int)EnmTextCode.EnmTextBigMonthCardLevelInvalid
        : count > assets.Levels(period).Count - State(period).Level ? (int)EnmTextCode.EnmTextBigMonthCardExceedMaxLevel : 0;

    public void BuyLevels(uint period, uint count) => Store(State(period) with {
        Level = checked(State(period).Level + count),
        Exp = State(period).Level + count == assets.Levels(period).Count ? 0 : State(period).Exp
    });

    public BigMonthCardRewardClaim ClaimRewards(uint period, uint level, bool all)
    {
        var selected = SelectRewards(period, level, all);
        if (selected.Result.Result == 0) Store(State(period) with { Claims = selected.Claims });
        return selected.Result;
    }

    public BigMonthCardRewardClaim PreviewRewards(uint period) => SelectRewards(period, 0, all: true).Result;

    private RewardSelection SelectRewards(uint period, uint level, bool all)
    {
        var state = State(period);
        if (!all && (level == 0 || level > state.Level)) return new(new((int)EnmTextCode.EnmTextBigMonthCardLevelInvalid, [], []), []);

        var claims = state.Claims.ToDictionary(row => row.Level);
        var levels = new List<uint>();
        var items = new List<ItemGrant>();

        foreach (var row in assets.Levels(period).Where(row => row.Level <= state.Level && (all || row.Level == level)))
        {
            var previous = claims.GetValueOrDefault(row.Level) ?? new(row.Level, false, false);
            var free = !previous.Free && row.Free.Count > 0;
            var paid = !previous.Paid && state.Grade != EnmBigMonthCardGrade.None && row.Paid.Count > 0;
            if (!free && !paid) continue;

            if (free) items.AddRange(row.Free);
            if (paid) items.AddRange(row.Paid);
            levels.Add(row.Level);
            claims[row.Level] = previous with { Free = previous.Free || free, Paid = previous.Paid || paid };
        }
        if (levels.Count == 0) return new(new((int)EnmTextCode.EnmTextBigMonthCardAlreadyClaimed, [], []), []);

        return new(new(0, levels, items), claims.Values.OrderBy(row => row.Level).ToArray());
    }

    public SCBigMonthCardClaimEventExpRsp ClaimEvents(uint period, uint id, bool all, Func<uint, bool> feature)
    {
        var state = State(period);
        var reply = new SCBigMonthCardClaimEventExpRsp { ClaimAuto = all, NewLevel = state.Level, NewExp = state.Exp };
        var config = assets.Events(period);
        if (!all && !config.Any(row => row.Id == id)) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardEventNotFound };

        var events = state.Events.ToDictionary(row => row.Id);

        foreach (var row in config.Where(row => all || row.Id == id))
        {
            var progress = events.GetValueOrDefault(row.Id) ?? new(row.Id, 0, false);
            var error = EventClaimError(state, row, progress, feature);

            if (error != 0)
            {
                if (!all)
                {
                    reply.Result = (int)error;
                    return reply;
                }
                continue;
            }
            var capped = row.EventPeriod != BigMonthCardEventPeriod.Period;
            var exp = capped ? Math.Min(row.AddExp, assets.WeeklyExperienceLimit - state.WeeklyExp) : row.AddExp;

            if (exp == 0)
            {
                if (!all) reply.Result = (int)EnmTextCode.EnmTextBigMonthCardExpLimitReached;
                continue;
            }
            events[row.Id] = progress with { Claimed = true };

            state = AddExperience(state, exp) with {
                DailyExp = checked(state.DailyExp + (row.EventPeriod == BigMonthCardEventPeriod.Daily ? exp : 0)),
                WeeklyExp = checked(state.WeeklyExp + (capped ? exp : 0))
            };
            reply.EventId.Add(row.Id);
            reply.TotalExp = checked(reply.TotalExp + exp);
        }
        if (reply.EventId.Count == 0 && reply.Result == 0) reply.Result = (int)EnmTextCode.EnmTextBigMonthCardEventNotFinish;
        Store(state with { Events = events.Values.OrderBy(row => row.Id).ToArray() });
        reply.NewLevel = state.Level;
        reply.NewExp = state.Exp;
        return reply;
    }

    private static EnmTextCode EventClaimError(BigMonthCardState state, BigMonthCardEventRow row,
        BigMonthCardEventState progress, Func<uint, bool> feature) =>
        progress.Claimed ? EnmTextCode.EnmTextBigMonthCardEventClaimed :
        !feature(row.PreCondition) || row.IsChargeShow && state.Grade == EnmBigMonthCardGrade.None ?
            EnmTextCode.EnmTextBigMonthCardEventLocked :
        progress.Progress < row.NeedCount ? EnmTextCode.EnmTextBigMonthCardEventNotFinish : (EnmTextCode)0;

    public IEnumerable<ulong> UnclaimedRedPointSources(BigMonthCardPeriod period, Func<uint, bool> feature)
    {
        var state = State(period.Row.Id);
        foreach (var row in assets.Events(state.Period))
        {
            var progress = state.Events.FirstOrDefault(item => item.Id == row.Id);
            if (progress is null || EventClaimError(state, row, progress, feature) != 0
                || row.EventPeriod != BigMonthCardEventPeriod.Period && state.WeeklyExp >= assets.WeeklyExperienceLimit)
                continue;

            var cycle = row.EventPeriod switch {
                BigMonthCardEventPeriod.Daily => state.Day,
                BigMonthCardEventPeriod.Weekly => state.Week,
                _ => period.Start.ToUnixTimeSeconds()
            };
            yield return RedPointSource(cycle, row.Id);
        }

        foreach (var row in assets.Levels(state.Period).Take((int)state.Level))
        {
            var claim = state.Claims.FirstOrDefault(item => item.Level == row.Level);
            // Reward slot IDs are below the native objective IDs and distinguish the free and paid tracks.
            if (row.Free.Count > 0 && claim?.Free != true)
                yield return RedPointSource(period.Start.ToUnixTimeSeconds(), row.Level * 2);
            if (row.Paid.Count > 0 && state.Grade != EnmBigMonthCardGrade.None && claim?.Paid != true)
                yield return RedPointSource(period.Start.ToUnixTimeSeconds(), row.Level * 2 + 1);
        }
    }

    private static ulong RedPointSource(long cycle, uint id) => ((ulong)cycle << 32) | id;

    private BigMonthCardState AddExperience(BigMonthCardState state, uint amount)
    {
        var levels = assets.Levels(state.Period);
        var level = state.Level;
        var exp = (ulong)state.Exp + amount;

        while (level < levels.Count && exp >= levels[(int)level].NeedExp)
        {
            exp -= levels[(int)level].NeedExp;
            level++;
        }
        return state with { Level = level, Exp = level == levels.Count ? 0 : checked((uint)exp) };
    }

    public int CheckGrade(uint period, uint goods, DateTimeOffset now)
    {
        var active = assets.Active(now);
        if (active?.Row.Id != period) return (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen;
        if (now >= active.BuyEnd) return (int)EnmTextCode.EnmTextBigMonthCardBuyTimeOver;

        var grade = State(period).Grade;
        if (grade == EnmBigMonthCardGrade.Prime) return (int)EnmTextCode.EnmTextBigMonthCardAlreadyPrime;

        if (goods == active.Row.UpgradeChargeId)
            return grade == EnmBigMonthCardGrade.Paid ? 0 : (int)EnmTextCode.EnmTextBigMonthCardNotBoughtYet;
        if (grade != EnmBigMonthCardGrade.None) return (int)EnmTextCode.EnmTextBigMonthCardAlreadyBought;

        return goods == active.Row.LowChargeId || goods == active.Row.HighChargeId ? 0 : (int)EnmTextCode.EnmTextBigMonthCardGoodsInvalid;
    }

    public void BuyGrade(BigMonthCardPeriod period, uint goods)
    {
        var prime = goods != period.Row.LowChargeId;
        var state = State(period.Row.Id);
        var level = prime ? Math.Min((uint)assets.Levels(state.Period).Count, checked(state.Level + assets.PrimeLevels)) : state.Level;

        Store(state with {
            Grade = prime ? EnmBigMonthCardGrade.Prime : EnmBigMonthCardGrade.Paid,
            Level = level,
            Exp = level == assets.Levels(state.Period).Count ? 0 : state.Exp
        });
    }

    public void Load(BigMonthCardSave state)
    {
        if (state.Periods.Select(row => row.Period).Distinct().Count() != state.Periods.Count)
            throw new InvalidDataException("Duplicate saved battle-pass periods");

        foreach (var row in state.Periods)
        {
            if (!assets.HasPeriod(row.Period) || !Enum.IsDefined(row.Grade) || row.Level > assets.Levels(row.Period).Count
                || row.Level < assets.Levels(row.Period).Count && row.Exp >= assets.Levels(row.Period)[(int)row.Level].NeedExp
                || row.Level == assets.Levels(row.Period).Count && row.Exp != 0 || row.WeeklyExp > assets.WeeklyExperienceLimit
                || row.Events.Select(item => item.Id).Distinct().Count() != row.Events.Count
                || row.Events.Any(item => assets.Events(row.Period).FirstOrDefault(config => config.Id == item.Id) is not {} config
                                          || item.Progress > config.NeedCount || item.Claimed && item.Progress < config.NeedCount)
                || row.Claims.Select(item => item.Level).Distinct().Count() != row.Claims.Count
                || row.Claims.Any(item => item.Level == 0 || item.Level > row.Level || item.Paid && row.Grade == EnmBigMonthCardGrade.None))
                throw new InvalidDataException($"Invalid saved battle-pass period {row.Period}");
        }
        _state = state;
        AcceptLoadedState();
    }
}
