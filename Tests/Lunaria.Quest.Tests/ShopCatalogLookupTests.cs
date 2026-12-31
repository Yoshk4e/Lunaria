using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed class ShopCatalogLookupTests
{
    private const uint ItemShop = 1, Cafe = 2, EmptyShop = 3;
    private const uint SharedGood = 7;

    private static ShopAssets Catalog() => new(
        new Dictionary<string, PShopTable> {
            ["items"] = new() { Id = ItemShop, GoodsGroupArray = [20, 10, 20] },
            ["cafe"] = new() { Id = Cafe, Type = 1, GoodsGroupArray = [30] },
            ["empty"] = new() { Id = EmptyShop, GoodsGroupArray = [999] }
        },
        new Dictionary<string, PShopGoodsTable> {
            ["shared"] = new() { Id = SharedGood, Group = 20, Priority = 2, ItemId = 100, ItemNum = 2, CostNum = 50 },
            ["first"] = new() { Id = 6, Group = 20, Priority = 1, ItemId = 101, ItemNum = 1 },
            ["tied"] = new() { Id = 8, Group = 20, Priority = 1, ItemId = 102, ItemNum = 1 },
            ["later-group"] = new() { Id = SharedGood, Group = 10, ItemId = 103, ItemNum = 3 }
        },
        new Dictionary<string, PShopBuffTable> {
            ["shared-cafe"] = new() { Id = SharedGood, Group = 30, ItemId = 200, CostNum = 5 }
        },
        new Dictionary<string, PShopGoodsPreconditionTable>());

    [Fact]
    public void CatalogKeepsGroupOrderAndRepeatedGroups()
    {
        Assert.Equal([6u, 8u, SharedGood, SharedGood, 6u, 8u, SharedGood], Catalog().Goods(ItemShop).Select(good => good.Id));
    }

    [Fact]
    public void ReusedIdsKeepTheirShopSpecificValues()
    {
        var catalog = Catalog();
        var item = catalog.GoodInShop(ItemShop, SharedGood)!;
        var coffee = catalog.GoodInShop(Cafe, SharedGood)!;

        Assert.Equal((100u, 2u, 50u), (item.ItemId, item.ItemNum, item.CostNum));
        Assert.Equal((200u, 1u, 5u), (coffee.ItemId, coffee.ItemNum, coffee.CostNum));
        Assert.Same(item, catalog.Goods(ItemShop).First(good => good.Id == SharedGood));
        Assert.Same(coffee, catalog.Good(SharedGood));
    }

    [Fact]
    public void GoodsMustExistInTheRequestedShop()
    {
        var catalog = Catalog();

        Assert.Null(catalog.GoodInShop(Cafe, 6));
        Assert.Null(catalog.GoodInShop(uint.MaxValue, SharedGood));
        Assert.Null(catalog.GoodInShop(ItemShop, uint.MaxValue));
    }

    [Fact]
    public void EmptyAndUnknownShopsHaveNoGoods()
    {
        var catalog = Catalog();

        Assert.True(catalog.ShopExists(EmptyShop));
        Assert.Empty(catalog.Goods(EmptyShop));
        Assert.Empty(catalog.Goods(uint.MaxValue));
    }

    [Fact]
    public void CachedCatalogsCannotBeModifiedByCallers()
    {
        var catalog = Catalog();
        var goods = catalog.Goods(ItemShop);

        Assert.Same(goods, catalog.Goods(ItemShop));
        Assert.Throws<NotSupportedException>(() => ((IList<ShopGood>)goods).Clear());
        Assert.Equal(7, catalog.Goods(ItemShop).Count);
    }
}
