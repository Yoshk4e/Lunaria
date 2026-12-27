using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Shop;

/// <summary>Purchase counts of the limited goods in the store menu.</summary>
public sealed partial class StoreManager(StoreAssets assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, ShopPurchase> __tracked_bought = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, ShopPurchase> _bought { get; }

    public IReadOnlyDictionary<uint, ShopPurchase> Entries => _bought;

    public void Load(IEnumerable<(uint Good, uint Count, DateTimeOffset Anchor)> persisted)
    {
        _bought.Clear();

        foreach (var (good, count, anchor) in persisted)
        {
            if (assets.IsLimited(good))
                _bought[good] = new ShopPurchase(count, anchor);
        }

        AcceptLoadedState();
    }

    /// <summary>Purchases left in the current period, or null for an unlimited good.</summary>
    public uint? Remaining(StoreGood good, DateTimeOffset now) =>
        good.IsLimited ? good.Row.LimitCount - Math.Min(BoughtOf(good, now), good.Row.LimitCount) : null;

    public void Record(StoreGood good, uint count, DateTimeOffset now)
    {
        if (!good.IsLimited)
            return;

        // A clock moved back must not reopen a period that is already used.
        var anchor = _bought.TryGetValue(good.Id, out var entry) && entry.Anchor > now ? entry.Anchor : now;
        _bought[good.Id] = new ShopPurchase(checked(BoughtOf(good, now) + count), anchor);
    }

    private uint BoughtOf(StoreGood good, DateTimeOffset now) =>
        _bought.TryGetValue(good.Id, out var entry) && !ShopManager.HasReset(PeriodOf(good.Row.LimitType), entry.Anchor, now) ?
            entry.Count :
            0;

    private static EnmPeriodType PeriodOf(StoreLimitType limit) => limit switch {
        StoreLimitType.Daily => EnmPeriodType.EnmPeriodDaily,
        StoreLimitType.Weekly => EnmPeriodType.EnmPeriodWeekly,
        StoreLimitType.Monthly => EnmPeriodType.EnmPeriodMonthly,
        _ => EnmPeriodType.EnmPeriodForever
    };
}
