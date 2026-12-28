using Lunaria.Common.Tracking;
using System.Globalization;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Shop;

public sealed record ShopPurchase(uint Count, DateTimeOffset Anchor);

/// <summary>
/// Purchase periods use EnmPeriodType: 1 daily, 2 weekly, 3 monthly, 4 forever. They are separate from shared quotas.
/// </summary>
public sealed partial class ShopManager(GameData assets) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Shop");

    private readonly TrackedSortedDictionary<uint, ShopPurchase> __tracked_bought = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, ShopPurchase> _bought { get; }
    [Untracked] private readonly HashSet<uint> _restocked = [];

    public IReadOnlyDictionary<uint, ShopPurchase> Entries => _bought;

    public int Count => _bought.Count;

    public bool IsEmpty => _bought.Count == 0;

    public void Load(IEnumerable<(uint Good, uint Count, DateTimeOffset Anchor)> persisted)
    {
        _bought.Clear();
        _restocked.Clear();

        foreach (var (good, count, anchor) in persisted)
        {
            if (assets.Shops.IsCapped(good))
                _bought[good] = new ShopPurchase(count, anchor);
        }
        AcceptLoadedState();
    }

    public bool ShopExists(uint shopId) => assets.Shops.ShopExists(shopId);

    public bool NeedsSatiety(uint shopId) => assets.Shops.NeedsSatiety(shopId);

    public IReadOnlyList<ShopGood> Goods(uint shopId) => assets.Shops.Goods(shopId);

    public ShopGood? GoodInShop(uint shopId, uint goodId) => assets.Shops.GoodInShop(shopId, goodId);

    public IReadOnlyList<ShopGoodsInfo> GoodsInfo(uint shopId, DateTimeOffset now, uint? intelCenterLevel = null) =>
        Goods(shopId).Where(good => good.Available(now)
                                    && (assets.Shops.Precondition(good.Id) is null || intelCenterLevel.HasValue)
                                    && (MeetsPrecondition(good, intelCenterLevel) ||
                                        assets.Shops.Precondition(good.Id)?.ShowLockGoods == true))
            .Select(good => ToGoodsInfo(good, good.LimitNum - Math.Min(BoughtOf(good, now), good.LimitNum), intelCenterLevel))
            .ToList();

    public bool MeetsPrecondition(ShopGood good, uint? intelCenterLevel = null) =>
        assets.Shops.Precondition(good.Id) is not { } condition
        || intelCenterLevel is { } level && level >= condition.Params1[0];

    /// <summary>The client shows period_num as the stock left (StoreNum) over the table's LimitNum.</summary>
    private ShopGoodsInfo ToGoodsInfo(ShopGood good, uint left, uint? intelCenterLevel) => new() {
        Id = good.Id,
        MoneyId = good.CostId,
        MoneyNum = good.CostNum,
        PeriodType = ToPeriodType(good.LimitType),
        PeriodNum = left,
        StartTime = good.StartTime,
        EndTime = good.EndTime,
        PrecondMet = MeetsPrecondition(good, intelCenterLevel),
        PrecondType = (uint)(assets.Shops.Precondition(good.Id)?.PrecondType1 ?? Resources.Tables.ShopPreconditionType.None),
        PrecondTarget = assets.Shops.Precondition(good.Id)?.Params1[0] ?? 0,
        PrecondCurrent = assets.Shops.Precondition(good.Id) is null ? 0 : intelCenterLevel!.Value
    };

    public uint BoughtOf(ShopGood good, DateTimeOffset now)
    {
        if (!good.IsLimited)
            return 0;

        RefreshOne(good, now);
        return _bought.TryGetValue(good.Id, out var entry) ? entry.Count : 0;
    }

    public int CheckQuota(ShopGood good, uint count, DateTimeOffset now)
    {
        if (!good.IsLimited || count == 0)
            return 0;

        var current = BoughtOf(good, now);

        if ((ulong)current + count > good.LimitNum)
            return (int)EnmTextCode.EnmTextShopGoodsNotEnough;

        return 0;
    }

    public int ConsumeQuota(ShopGood good, uint count, DateTimeOffset now)
    {
        if (!good.IsLimited || count == 0)
            return 0;

        RefreshOne(good, now);

        var current = _bought.TryGetValue(good.Id, out var entry) ? entry.Count : 0;

        if ((ulong)current + count > good.LimitNum)
            return (int)EnmTextCode.EnmTextShopGoodsNotEnough;

        var anchor = entry is not null && entry.Anchor > now ? entry.Anchor : now;
        _bought[good.Id] = new ShopPurchase(current + count, anchor);

        return 0;
    }

    private bool RefreshOne(ShopGood good, DateTimeOffset now)
    {
        if (!_bought.TryGetValue(good.Id, out var entry))
            return false;

        if (!HasReset(ToPeriodType(good.LimitType), entry.Anchor, now))
            return false;

        _bought[good.Id] = entry with { Count = 0, Anchor = now };
        if (entry.Count > 0) _restocked.Add(good.Id);

        return true;
    }

    public IReadOnlyList<uint> DrainRestocks(DateTimeOffset now)
    {
        foreach (var id in _bought.Keys.ToArray())
            if (assets.Shops.Good(id) is { } good) RefreshOne(good, now);

        var restocked = _restocked.Order().ToArray();
        _restocked.Clear();
        return restocked;
    }

    internal static bool HasReset(EnmPeriodType period, DateTimeOffset anchor, DateTimeOffset now) =>
        period switch {
            EnmPeriodType.EnmPeriodDaily => GameDay.Start(now) > GameDay.Start(anchor),
            EnmPeriodType.EnmPeriodWeekly => WeekOf(now) > WeekOf(anchor),
            EnmPeriodType.EnmPeriodMonthly => MonthOf(now) > MonthOf(anchor),
            _ => false
        };

    private static EnmPeriodType ToPeriodType(int limitType) => limitType switch {
        1 => EnmPeriodType.EnmPeriodDaily,
        2 => EnmPeriodType.EnmPeriodWeekly,
        3 => EnmPeriodType.EnmPeriodMonthly,
        4 => EnmPeriodType.EnmPeriodForever,
        _ => EnmPeriodType.EnmPeriodNone
    };

    private static int WeekOf(DateTimeOffset moment)
    {
        var date = GameDay.Start(moment).UtcDateTime;

        return ISOWeek.GetYear(date) * 100
               + ISOWeek.GetWeekOfYear(date);
    }

    private static int MonthOf(DateTimeOffset moment) =>
        GameDay.Start(moment).Year * 12 + GameDay.Start(moment).Month;

    public ulong NextRefreshTime(uint shopId, DateTimeOffset now)
    {
        var refreshes = Goods(shopId).Select(good => NextReset(ToPeriodType(good.LimitType), now))
            .Where(time => time is not null).Select(time => time!.Value);
        var next = refreshes.Cast<DateTimeOffset?>().Min();
        return next is { } at ? checked((ulong)at.ToUnixTimeSeconds()) : 0;
    }

    private static DateTimeOffset? NextReset(EnmPeriodType period, DateTimeOffset now)
    {
        var day = GameDay.Start(now);

        return period switch {
            EnmPeriodType.EnmPeriodDaily => day.AddDays(1),
            EnmPeriodType.EnmPeriodWeekly => day.AddDays(7 - ((int)day.DayOfWeek + 6) % 7),
            EnmPeriodType.EnmPeriodMonthly => new DateTimeOffset(day.Year, day.Month, 1, GameDay.ResetHour, 0, 0, TimeSpan.Zero).AddMonths(1),
            _ => null
        };
    }
}
