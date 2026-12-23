using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    public uint CurrencyId => _run is not { } run ? 0
        : assets.Wanted.Poster(assets.Wanted.Entry(run.EntryId)!.WantedPosterId)!.CurrencyId;
    public uint CoinsCurrent => _run?.CoinsCurrent ?? 0;

    public void CreditCoins(uint amount)
    {
        var run = _run ?? throw new InvalidOperationException("Cannot credit Wanted currency outside a run.");
        var current = checked(run.CoinsCurrent + amount);
        var total = checked(run.CoinsTotal + amount);
        if (current > assets.Items.HoldLimit(CurrencyId))
            throw new InvalidOperationException($"Wanted currency {CurrencyId} exceeds its holding limit.");
        run.CoinsCurrent = current;
        run.CoinsTotal = total;
    }

    public int SpendCoins(uint amount)
    {
        if (_run is not { } run) return (int)EnmTextCode.EnmTextWantedNotInWanted;
        if (amount > run.CoinsCurrent) return (int)EnmTextCode.EnmTextWantedCoinNotEnough;
        run.CoinsCurrent -= amount;
        run.Effects = run.Effects with { Spent = checked(run.Effects.Spent + amount) };
        TriggerEffects(Lunaria.Game.Resources.WantedEffectTrigger.Spend, ActiveEffectIds);
        FlushEffectAwards(notify: true);
        return 0;
    }
}
