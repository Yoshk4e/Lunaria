using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <param name="MoneyType">The wallet currency of the price, or null for a good sold through the charge catalog.</param>
/// <param name="Trait">The trait item and the number of copies from which the good is no longer sold.</param>
public sealed record StoreGood(
    PStoreTable Row,
    int? MoneyType,
    ulong OnShelfTime,
    ulong TakeDownTime,
    uint RequirementValue,
    (uint ItemId, uint Copies)? Trait
)
{
    public uint Id => Row.Id;
    public uint ItemId => Row.ItemId;
    public uint ItemNum => Row.ItemNum;
    public bool IsLimited => Row.LimitCount > 0 && Row.LimitType > StoreLimitType.Unlimited;

    public bool Available(DateTimeOffset now) => !Row.IsHide
                                                 && (OnShelfTime == 0 || now.ToUnixTimeSeconds() >= (long)OnShelfTime)
                                                 && (TakeDownTime == 0 || now.ToUnixTimeSeconds() <= (long)TakeDownTime);
}

/// <summary>Goods of the store menu, listed per charge type. NPC shops are in <see cref="ShopAssets"/>.</summary>
public sealed class StoreAssets
{
    private const uint TraitCopies = 3;

    private readonly Dictionary<uint, StoreGood> _goods;
    private readonly Dictionary<ChargeType, IReadOnlyList<StoreGood>> _goodsByTab;

    public StoreAssets(IEnumerable<PStoreTable> rows, ItemAssets items)
    {
        _goods = rows.Select(row => ToGood(row, items)).ToDictionary(good => good.Id);
        _goodsByTab = _goods.Values.GroupBy(good => good.Row.ChargeType)
            .ToDictionary(group => group.Key,
                group => (IReadOnlyList<StoreGood>)Array.AsReadOnly(group.OrderBy(good => good.Id).ToArray()));
    }

    public static bool IsStoreTab(uint chargeType) => (ChargeType)chargeType is ChargeType.StoreGift or ChargeType.StoreItem;

    public IReadOnlyList<StoreGood> Goods(uint chargeType) => _goodsByTab.GetValueOrDefault((ChargeType)chargeType) ?? [];

    public StoreGood? Good(uint chargeType, uint id) =>
        _goods.GetValueOrDefault(id) is {} good && (uint)good.Row.ChargeType == chargeType ? good : null;

    /// <summary>The gift sold by a charge, when both tables agree on it.</summary>
    public StoreGood? Charged(PChargeTable charge) =>
        Good((uint)ChargeType.StoreGift, charge.SubId) is { Row.CurrencyType: StoreCurrencyType.Fiat } good
        && good.Row.CurrencyParam == charge.Id ? good : null;

    public bool IsLimited(uint id) => _goods.GetValueOrDefault(id)?.IsLimited == true;

    private static StoreGood ToGood(PStoreTable row, ItemAssets items)
    {
        var table = row is PStoreTableGift ? "P_StoreTable_Gift.json" : "P_StoreTable_Item.json";

        if (!IsStoreTab((uint)row.ChargeType) || !items.Exists(row.ItemId) || row.ItemNum == 0)
            throw new ResourceException(table, $"invalid store good {row.Id}");

        // The recovered catalog does not use these rules. Reject them instead of selling at the wrong price or time.
        if (row.DiscountPrice is not null || row.ShowRequirementType != StoreRequirementType.None
                                          || row.LimitType == StoreLimitType.Activity
                                          || row.RequirementType == StoreRequirementType.AccumulatedItem
                                          || row.UnavailableType is not (0 or TraitCopies))
            throw new ResourceException(table, $"unsupported rule on store good {row.Id}");

        int? money = null;

        if (row.CurrencyType != StoreCurrencyType.Fiat)
            money = items.MoneyTypeOf(row.CurrencyParam)
                    ?? throw new ResourceException(table, $"store good {row.Id} is not priced in a wallet currency");

        return new StoreGood(row, money,
            ShopAssets.Timestamp(row.OnShelfTime, row.OnShelfTimeType, table),
            ShopAssets.Timestamp(row.TakeDownTime, row.TakeDownTimeType, table),
            row.RequirementType == StoreRequirementType.None ? 0 : Number(row.RequirementParam, 0),
            row.UnavailableType == TraitCopies ? (Number(row.UnavailableParam, 0), Number(row.UnavailableParam, 1)) : null);

        uint Number(List<string> values, int index) =>
            index < values.Count && uint.TryParse(values[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value) ?
                value :
                throw new ResourceException(table, $"invalid condition on store good {row.Id}");
    }
}
