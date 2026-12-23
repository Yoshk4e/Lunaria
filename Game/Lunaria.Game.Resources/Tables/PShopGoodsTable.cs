namespace Lunaria.Game.Resources.Tables;

[GameTable("P_ShopGoodsTable.json", Root = "P_ShopGoodsTable")]
public record PShopGoodsTable : TableRow
{
    public uint Id { get; init; }
    public uint Group { get; init; }
    public uint ItemId { get; init; }
    public uint ItemNum { get; init; }
    public uint CostId { get; init; }
    public uint CostNum { get; init; }
    public uint Priority { get; init; }
    public int LimitNum { get; init; }
    public int LimitType { get; init; }
    public int TimeType { get; init; }
    public string StartTime { get; init; } = "";
    public uint StartTimeType { get; init; }
    public string EndTime { get; init; } = "";
    public uint EndTimeType { get; init; }
    public uint DiscountNum { get; init; }
}
