namespace Lunaria.Game.Resources.Tables;

public abstract record PStoreTable : TableRow
{
    public uint Id { get; init; }
    public ChargeType ChargeType { get; init; }
    public uint ItemId { get; init; }
    public uint ItemNum { get; init; }
    public StoreCurrencyType CurrencyType { get; init; }
    public uint CurrencyParam { get; init; }
    public uint OriginalPrice { get; init; }
    public string OnShelfTime { get; init; } = "";
    public uint OnShelfTimeType { get; init; }
    public string TakeDownTime { get; init; } = "";
    public uint TakeDownTimeType { get; init; }
    public uint MaxCountOnce { get; init; }
    public StoreLimitType LimitType { get; init; }
    public uint LimitCount { get; init; }
    public StoreRequirementType RequirementType { get; init; }
    public List<string> RequirementParam { get; init; } = [];
    public uint UnavailableType { get; init; }
    public List<string> UnavailableParam { get; init; } = [];
    public uint? DiscountPrice { get; init; }
    public bool IsHide { get; init; }
    public StoreRequirementType ShowRequirementType { get; init; }
    public uint FakeOriginalPrice { get; init; }
}

[GameTable("P_StoreTable_Gift.json", Root = "P_StoreTable_Gift")]
public sealed record PStoreTableGift : PStoreTable;

[GameTable("P_StoreTable_Item.json", Root = "P_StoreTable_Item")]
public sealed record PStoreTableItem : PStoreTable;

public enum StoreCurrencyType
{
    Fiat = 1,
    Game = 2
}

public enum StoreLimitType
{
    None = 0,
    Unlimited = 1,
    Daily = 2,
    Weekly = 3,
    Monthly = 4,
    Forever = 5,
    Activity = 6
}

public enum StoreRequirementType
{
    None = 0,
    PlayerLevel = 1,
    CharacterOwned = 2,
    AccumulatedItem = 3
}
