using Lunaria.Game.Resources.Tables;
using System.Globalization;

namespace Lunaria.Game.Resources;

public sealed class ShopAssets
{
    private readonly Dictionary<uint, IReadOnlyList<ShopGood>> _goodsByShop = [];
    private readonly Dictionary<(uint Shop, uint Good), ShopGood> _goodsInShop = [];
    private readonly Dictionary<uint, ShopGood> _goodsById = [];
    private readonly Dictionary<uint, PShopTable> _shops = [];
    private readonly Dictionary<uint, PShopGoodsPreconditionTable> _preconditions;

    public ShopAssets(
        IReadOnlyDictionary<string, PShopTable> shops,
        IReadOnlyDictionary<string, PShopGoodsTable> goods,
        IReadOnlyDictionary<string, PShopBuffTable> buffGoods,
        IReadOnlyDictionary<string, PShopGoodsPreconditionTable> preconditions
    )
    {
        // Type 1 shops (cafes) list P_ShopBuffTable groups, which have no ItemNum: each purchase gives one item.
        _preconditions = preconditions.Values.ToDictionary(row => row.Id);

        foreach (var condition in _preconditions.Values)
            ValidateCondition(condition);

        var all = goods.Values.Select(ToGood).Concat(buffGoods.Values
            .Select(row => new ShopGood(row.Id, row.Group, row.ItemId, 1, row.CostId, row.CostNum, row.Priority,
                row.LimitNum, row.LimitType, Timestamp(row.StartTime, row.StartTimeType), Timestamp(row.EndTime, row.EndTimeType))));

        foreach (var row in shops.Values)
        {
            _shops[row.Id] = row;
        }

        var goodsByGroup = new Dictionary<uint, ShopGood[]>();
        foreach (var group in all.GroupBy(good => good.Group))
        {
            goodsByGroup[group.Key] = group
                .OrderBy(good => good.Priority)
                .ThenBy(good => good.Id)
                .ToArray();
        }

        foreach (var good in goodsByGroup.Values.SelectMany(g => g))
        {
            _goodsById[good.Id] = good;
        }

        if (_shops.Count == 0)
            throw new ResourceException("P_ShopTable.json", "p_shoptable has no rows");

        if (_goodsById.Count == 0)
            throw new ResourceException("P_ShopGoodsTable.json", "p_shopgoodstable has no rows");

        foreach (var shop in _shops.Values)
        {
            var catalog = shop.GoodsGroupArray.SelectMany(group => goodsByGroup.GetValueOrDefault(group) ?? []).ToArray();
            _goodsByShop[shop.Id] = Array.AsReadOnly(catalog);
            foreach (var good in catalog)
                _goodsInShop.TryAdd((shop.Id, good.Id), good);
        }
    }

    public int ShopCount => _shops.Count;
    public int GoodCount => _goodsById.Count;
    public ShopGood? Good(uint id) => _goodsById.GetValueOrDefault(id);

    public bool ShopExists(uint shopId) => _shops.ContainsKey(shopId);

    public bool IsCapped(uint goodId) =>
        _goodsById.GetValueOrDefault(goodId)?.LimitNum > 0;

    public bool NeedsSatiety(uint shopId) => _shops.GetValueOrDefault(shopId)?.NeedDecSatiety ?? false;

    public uint UnlockCondition(uint shopId) => _shops.GetValueOrDefault(shopId)?.UnlockCondition ?? 0;

    public PShopGoodsPreconditionTable? Precondition(uint goodId) => _preconditions.GetValueOrDefault(goodId);

    public IReadOnlyList<ShopGood> Goods(uint shopId) => _goodsByShop.GetValueOrDefault(shopId) ?? [];

    // The item and cafe tables reuse six IDs for different items and prices.
    public ShopGood? GoodInShop(uint shopId, uint goodId) =>
        _goodsInShop.GetValueOrDefault((shopId, goodId));

    private static ShopGood ToGood(PShopGoodsTable row) => new(
        row.Id,
        row.Group,
        row.ItemId,
        row.ItemNum,
        row.CostId,
        row.CostNum,
        row.Priority,
        (uint)Math.Max(0, row.LimitNum),
        row.LimitType,
        Timestamp(row.StartTime, row.StartTimeType),
        Timestamp(row.EndTime, row.EndTimeType));

    internal static ulong Timestamp(string value, uint timeZoneType, string table = "P_ShopGoodsTable.json")
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        if (!DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var local) || timeZoneType > 1)
            throw new ResourceException(table, $"invalid shop time '{value}' or zone {timeZoneType}");

        var offset = timeZoneType == 1 ? TimeSpan.FromHours(8) : TimeSpan.Zero;
        return checked((ulong)new DateTimeOffset(local, offset).ToUnixTimeSeconds());
    }

    private static void ValidateCondition(PShopGoodsPreconditionTable condition)
    {
        // The recovered catalog only uses institute level. Reject new, unsupported rules instead of unlocking them.
        if (condition.PrecondType1 != ShopPreconditionType.IntelCenterLevel || condition.Params1.Count != 1
                                                                            || condition.PrecondType2 != ShopPreconditionType.None)
            throw new ResourceException("P_ShopGoodsPreconditionTable.json", $"unsupported precondition on good {condition.Id}");
    }
}
