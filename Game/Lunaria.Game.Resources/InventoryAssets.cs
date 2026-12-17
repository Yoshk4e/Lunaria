using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class InventoryAssets
{
    private const int DaysInWeek = 7;
    private readonly Dictionary<uint, PBagTable> _bags;
    private readonly Dictionary<uint, uint> _bagIds;
    private readonly Dictionary<uint, PItemTable> _items;

    public InventoryAssets(IReadOnlyDictionary<string, PBagTable> bags,
        IReadOnlyDictionary<string, PItemTypeTable> types, IReadOnlyDictionary<string, PItemTable> items)
    {
        _bags = bags.Values.ToDictionary(row => row.Id);
        var byType = types.Values.ToDictionary(row => row.Id, row => row.BagId);
        _bagIds = items.Values.ToDictionary(row => row.Id, row => byType.TryGetValue((uint)row.ShowType, out var bag)
            && _bags.ContainsKey(bag) ? bag : throw new ResourceException("P_ItemTypeTable.json", $"item {row.Id} has no bag"));
        _items = items.Values.ToDictionary(row => row.Id);
    }

    public int TotalCapacity => checked((int)_bags.Values.Sum(row => (long)row.MaxCell));
    public uint BagId(uint item) => _bagIds[item];
    public BagType BagType(uint item) => _bags[BagId(item)].BagType;
    public uint Capacity(uint item) => _bags[BagId(item)].MaxCell;
    public uint Capacity(BagType type) => _bags.Values.Single(row => row.BagType == type).MaxCell;

    public uint Expiry(PItemTable item, DateTimeOffset now) => item.TimeLimitType switch {
        ItemTimeLimitType.None => 0,
        ItemTimeLimitType.Absolute => checked((uint)DateTimeOffset.ParseExact(item.AbsoluteExpireTime,
            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUnixTimeSeconds()),
        ItemTimeLimitType.Cooldown => checked((uint)(now.ToUnixTimeSeconds() + item.ExpireCDSecond)),
        ItemTimeLimitType.Cycle => checked((uint)NextReset(now, item.ClearCycle).ToUnixTimeSeconds()),
        ItemTimeLimitType.NextWeek => checked((uint)NextReset(now, ItemRefreshType.Weekly).ToUnixTimeSeconds()),
        _ => throw new ResourceException("P_ItemTable.json", $"item {item.Id} has unknown time limit {item.TimeLimitType}")
    };

    public IReadOnlyList<ItemGrant> ExpiryRewards(uint id, uint count)
    {
        var item = _items[id];
        return item.ExchangeItem.Count switch {
            0 => [],
            2 => [new ItemGrant(item.ExchangeItem[0], checked(item.ExchangeItem[1] * count))],
            _ => throw new ResourceException("P_ItemTable.json", $"item {id} has invalid expiry conversion")
        };
    }

    private static DateTimeOffset NextReset(DateTimeOffset now, ItemRefreshType cycle)
    {
        var day = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(GameDay.ResetHour);
        var boundary = cycle switch {
            ItemRefreshType.Daily => day,
            ItemRefreshType.Weekly => day.AddDays(-((DaysInWeek + (int)day.DayOfWeek - (int)DayOfWeek.Monday) % DaysInWeek)),
            ItemRefreshType.Monthly => new DateTimeOffset(day.Year, day.Month, 1, GameDay.ResetHour, 0, 0, TimeSpan.Zero),
            _ => throw new ResourceException("P_ItemTable.json", $"unknown item refresh cycle {cycle}")
        };
        if (boundary > now) return boundary;
        return cycle switch {
            ItemRefreshType.Daily => boundary.AddDays(1),
            ItemRefreshType.Weekly => boundary.AddDays(DaysInWeek),
            ItemRefreshType.Monthly => boundary.AddMonths(1),
            _ => throw new InvalidOperationException("Invalid item refresh cycle")
        };
    }
}
