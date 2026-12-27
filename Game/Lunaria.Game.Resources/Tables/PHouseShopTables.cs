namespace Lunaria.Game.Resources.Tables;

[GameTable("P_HouseShopGoodsTable.json", Root = "P_HouseShopGoodsTable")]
public sealed record PHouseShopGoodsTable : TableRow
{
    public uint Id { get; init; }
    public uint MemberLevel { get; init; }
    public uint ItemId { get; init; }
    public uint Price { get; init; }
    public uint ItemCount { get; init; }
    public uint Weight { get; init; }
    public uint Version { get; init; }
}

[GameTable("P_HouseShopMemberLevelTable.json", Root = "P_HouseShopMemberLevelTable")]
public sealed record PHouseShopMemberLevelTable : TableRow
{
    public uint Id { get; init; }
    public uint GoodsNum { get; init; }
    public uint Exp { get; init; }
}

[GameTable("P_HouseShopRefreshTable.json", Root = "P_HouseShopRefreshTable")]
public sealed record PHouseShopRefreshTable : TableRow
{
    public uint Id { get; init; }
    public uint RefreshCost { get; init; }
}
