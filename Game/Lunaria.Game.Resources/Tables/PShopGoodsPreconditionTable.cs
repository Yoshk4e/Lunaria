namespace Lunaria.Game.Resources.Tables;

public enum ShopPreconditionType
{
    None = 0,
    TokenSpend = 1,
    IntelCenterLevel = 2,
    LockPickingPin = 3,
    TokenGet = 4,
    ItemGet = 5,
    PlayerLevel = 6,
    FinishTaskId = 7,
    LoginDays = 8,
    FeatureUnlock = 9,
    OwnHouse = 10
}

[GameTable("P_ShopGoodsPreconditionTable.json", Root = "P_ShopGoodsPreconditionTable")]
public record PShopGoodsPreconditionTable : TableRow
{
    public uint Id { get; init; }
    public ShopPreconditionType PrecondType1 { get; init; }
    public List<uint> Params1 { get; init; } = [];
    public ShopPreconditionType PrecondType2 { get; init; }
    public List<uint> Params2 { get; init; } = [];
    public bool ShowLockGoods { get; init; }
}
