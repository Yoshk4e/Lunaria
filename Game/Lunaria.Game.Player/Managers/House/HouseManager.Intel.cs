using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class HouseManager
{
    private sealed class DueOutput(uint house, HouseOutputTimer timer, HouseTimedOutput rule, long count)
    {
        public uint House { get; } = house;
        public HouseOutputTimer Timer { get; set; } = timer;
        public HouseTimedOutput Rule { get; } = rule;
        public long Remaining { get; set; } = count;
        public long NextTime => Timer.LastAttemptTime + Rule.IntervalSeconds;
    }

    public bool SettleProduction(DateTimeOffset now, Func<int, long> balance, Func<int, long, bool> debit)
    {
        var changed = false;
        var due = new List<DueOutput>();

        foreach (var state in _houses.Values.Where(state => state.State == EnmHouseState.Open).ToArray())
        {
            changed |= RefreshIncomeRate(state.HouseId, now);
            changed |= SettleBaseIntel(state.HouseId, now);

            foreach (var timer in state.OutputTimers)
            {
                var character = Character(timer.CharacterUid);
                if (character is null) throw new InvalidDataException($"Missing dispatched character {timer.CharacterUid}");

                var rule = assets.HouseDispatch.TimedOutputs(assets.Houses.Get(state.HouseId)!, character.Id, character.Level)
                    .Single(output => output.EffectId == timer.EffectId);
                var count = Math.Max(0, (now.ToUnixTimeSeconds() - timer.LastAttemptTime) / rule.IntervalSeconds);
                if (count > 0) due.Add(new(state.HouseId, timer, rule, count));
            }
        }
        foreach (var output in due.Where(output => output.Rule.Cost == 0)) Produce(output, output.Remaining);

        foreach (var currency in due.Where(output => output.Rule.Cost > 0).GroupBy(output => output.Rule.MoneyType))
            ProducePaid(currency.ToList(), balance, debit);

        foreach (var output in due)
        {
            var state = _houses[output.House];
            var attemptedThrough = output.Timer.LastAttemptTime + output.Remaining * output.Rule.IntervalSeconds;
            var timer = output.Timer with { LastAttemptTime = attemptedThrough };

            _houses[output.House] = state with {
                OutputTimers = state.OutputTimers
                    .Select(old => old.CharacterUid == timer.CharacterUid && old.EffectId == timer.EffectId ? timer : old).ToArray()
            };
        }
        return changed || due.Count > 0;
    }

    private void ProducePaid(List<DueOutput> due, Func<int, long> balance, Func<int, long, bool> debit)
    {
        while (due.Count > 0)
        {
            var currency = due[0].Rule.MoneyType;
            var cycleCost = due.Sum(output => (long)output.Rule.Cost);
            var cycles = Math.Min(due.Min(output => output.Remaining), balance(currency) / cycleCost);

            if (cycles > 0)
            {
                if (!debit(currency, checked(cycles * cycleCost))) throw new InvalidOperationException("Intel production debit failed");

                foreach (var output in due) Produce(output, cycles);
                due.RemoveAll(output => output.Remaining == 0);
                continue;
            }

            foreach (var output in due.OrderBy(output => output.NextTime).ThenBy(output => output.House)
                         .ThenBy(output => output.Timer.CharacterUid).ToArray())
            {
                if (balance(currency) >= output.Rule.Cost && debit(currency, output.Rule.Cost)) Produce(output, 1);
                else due.Remove(output);
                if (output.Remaining == 0) due.Remove(output);
            }
        }
    }

    private void Produce(DueOutput output, long count)
    {
        var state = _houses[output.House];
        var items = state.TimedItems.ToDictionary(item => item.ItemId, item => item.Count);
        var amount = checked((uint)(count * output.Rule.Amount));
        items[output.Rule.ItemId] = checked(items.GetValueOrDefault(output.Rule.ItemId) + amount);
        _houses[output.House] = state with { TimedItems = items.Select(pair => new ItemGrant(pair.Key, pair.Value)).ToArray() };
        var time = checked(output.Timer.LastAttemptTime + count * output.Rule.IntervalSeconds);
        output.Timer = output.Timer with { LastAttemptTime = time, LastRewardTime = time };
        output.Remaining -= count;
    }

    private bool SettleBaseIntel(uint id, DateTimeOffset now)
    {
        var state = _houses[id];
        var house = assets.Houses.Get(id)!;
        if (house.HouseType != HouseType.Intel) return false;

        var interval = checked((long)assets.HouseDispatch.IntelIncomeIntervalMinutes * 60);
        var windows = Math.Max(0, now.ToUnixTimeSeconds() / interval - state.IntelAnchor / interval);
        if (windows == 0) return false;

        var remaining = Math.Max(0L, assets.HouseDispatch.IntelPoolCapacity - _houses.Values.Sum(value => (long)value.IntelPending));
        var income = Math.Min(remaining, checked(windows * interval / 60 * house.BasicOutput));

        _houses[id] = state with {
            IntelAnchor = now.ToUnixTimeSeconds() / interval * interval,
            IntelPending = checked(state.IntelPending + (uint)income)
        };
        return true;
    }

    public SCIntelCenterInfoRsp IntelInfo() => new() {
        IntelLevel = _system.IntelLevel, TotalIntelCoinEarned = _system.IntelExperience,
        PendingIncome = checked((uint)_houses.Values.Sum(state => (long)state.IntelPending)),
        TimedItemPendingList = {
            _houses.Values.SelectMany(state => state.TimedItems).GroupBy(item => item.ItemId)
                .Select(group => new ItemIdCount { ItemId = group.Key, Count = checked((uint)group.Sum(item => (long)item.Count)) })
        },
        TimedOutputCharList = { _houses.Values.SelectMany(TimedOutputData) }
    };

    public IReadOnlyList<IntelBuildingIncome> IntelIncome() => _houses.Values
        .Where(state => state.IntelPending > 0 || state.TimedItems.Count > 0).OrderBy(state => state.HouseId)
        .Select(state => new IntelBuildingIncome {
            HouseId = state.HouseId, Income = state.IntelPending,
            IncomePerMinute = assets.Houses.Get(state.HouseId)!.BasicOutput,
            TimedItems = { state.TimedItems.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        }).ToArray();

    public int CheckIntelClaim(DateTimeOffset now) =>
        now.ToUnixTimeSeconds() - _system.LastIntelClaimTime < assets.HouseDispatch.IntelClaimCooldown ?
            (int)EnmTextCode.EnmTextIntelCollectCd :
            !_houses.Values.Any(state => state.IntelPending > 0 || state.TimedItems.Count > 0) ?
                (int)EnmTextCode.EnmTextHouseNoIncome :
                0;

    public void MarkIntelClaimed(DateTimeOffset now)
    {
        foreach (var state in _houses.Values.Where(state => state.IntelPending > 0 || state.TimedItems.Count > 0).ToArray())
            _houses[state.HouseId] = state with { IntelPending = 0, TimedItems = [] };
        _system = _system with { LastIntelClaimTime = Math.Max(_system.LastIntelClaimTime, now.ToUnixTimeSeconds()) };
    }

    public void AddIntelExperience(ulong amount) => _system = _system with { IntelExperience = checked(_system.IntelExperience + amount) };

    public int CheckIntelUpgrade()
    {
        var next = assets.HouseDispatch.IntelLevel(_system.IntelLevel + 1);

        return next is null ? (int)EnmTextCode.EnmTextIntelLevelMax :
            _system.IntelExperience < next.UpgradeCost ? (int)EnmTextCode.EnmTextIntelUpgradeConditionNotMet : 0;
    }

    public IReadOnlyList<ItemGrant> UpgradeIntel()
    {
        var next = assets.HouseDispatch.IntelLevel(_system.IntelLevel + 1)!;
        _system = _system with { IntelLevel = next.IntelLevel, IntelExperience = _system.IntelExperience - next.UpgradeCost };
        return assets.HouseDispatch.UpgradeRewards(next.IntelLevel);
    }
}
