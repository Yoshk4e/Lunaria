using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class HouseManager
{
    private const ulong SecondsPerMinute = 60;

    // Keep sixtieths of a coin so upgrades and claims do not discard fractional income.
    private ulong AccruedUnits(HouseState state, DateTimeOffset now)
    {
        if (state.State != EnmHouseState.Open) return 0;

        var end = Math.Min(now.ToUnixTimeSeconds(), checked(_system.LastClaimTime + assets.Houses.IncomeLimitSeconds));
        var elapsed = (ulong)Math.Max(0, end - state.IncomeAnchor);
        return checked(state.IncomeUnits + elapsed * state.IncomePerMinute);
    }

    public uint AccruedIncome(uint id, DateTimeOffset now) =>
        _houses.TryGetValue(id, out var state) ? checked((uint)(AccruedUnits(state, now) / SecondsPerMinute)) : 0;

    public int CheckClaimIncome(DateTimeOffset now)
    {
        if (now.ToUnixTimeSeconds() - _system.LastClaimTime < assets.Houses.IncomeClaimCooldown)
            return (int)EnmTextCode.EnmTextHouseIncomeCd;

        return _houses.Keys.Any(id => AccruedIncome(id, now) > 0) ? 0 : (int)EnmTextCode.EnmTextHouseNoIncome;
    }

    public bool IsIncomeFull(DateTimeOffset now) =>
        now.ToUnixTimeSeconds() - _system.LastClaimTime >= assets.Houses.IncomeLimitSeconds;

    public IReadOnlyList<ItemGrant> IncomeRewards(DateTimeOffset now)
    {
        var total = _houses.Keys.Aggregate(0ul, (sum, id) => checked(sum + AccruedIncome(id, now)));

        var item = assets.Items.CurrencyItemFor((int)HouseCurrency)
                   ?? throw new InvalidOperationException("House coin item is missing");
        return total == 0 ? [] : [new ItemGrant(item, checked((uint)total))];
    }

    public void MarkIncomeClaimed(DateTimeOffset now)
    {
        ulong total = 0;

        foreach (var state in _houses.Values.ToArray())
        {
            if (state.State != EnmHouseState.Open) continue;

            var units = AccruedUnits(state, now);
            total = checked(total + units / SecondsPerMinute);

            _houses[state.HouseId] = state with {
                IncomeUnits = units % SecondsPerMinute,
                IncomeAnchor = Math.Max(state.IncomeAnchor, now.ToUnixTimeSeconds())
            };
        }

        _system = _system with {
            LastClaimTime = Math.Max(_system.LastClaimTime, now.ToUnixTimeSeconds()),
            AccumulatedIncome = checked(_system.AccumulatedIncome + total)
        };
    }
}
