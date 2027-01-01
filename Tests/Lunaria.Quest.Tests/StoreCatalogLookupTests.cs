using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoreCatalogLookupTests(QuestGameplayFixture fixture)
{
    private const uint Gifts = (uint)ChargeType.StoreGift;
    private const uint Items = (uint)ChargeType.StoreItem;
    private const uint Material = 11201003;
    private const uint HiddenGift = 10;
    private const uint ItemGood = 20;
    private const uint TimedGift = 30;

    private StoreAssets Catalog() => new([
        new PStoreTableGift {
            Id = TimedGift, ChargeType = ChargeType.StoreGift, ItemId = Material, ItemNum = 1,
            CurrencyType = StoreCurrencyType.Fiat, OnShelfTime = "2027-01-01 00:00:00", TakeDownTime = "2027-01-02 00:00:00"
        },
        new PStoreTableItem {
            Id = ItemGood, ChargeType = ChargeType.StoreItem, ItemId = Material, ItemNum = 1,
            CurrencyType = StoreCurrencyType.Fiat
        },
        new PStoreTableGift {
            Id = HiddenGift, ChargeType = ChargeType.StoreGift, ItemId = Material, ItemNum = 1,
            CurrencyType = StoreCurrencyType.Fiat, IsHide = true
        }
    ], fixture.Data.Items);

    [Fact]
    public void GoodsStayInTabAndIdOrder()
    {
        var assets = Catalog();

        Assert.Equal([HiddenGift, TimedGift], assets.Goods(Gifts).Select(good => good.Id));
        Assert.Equal([ItemGood], assets.Goods(Items).Select(good => good.Id));
        Assert.All(assets.Goods(Gifts), good => Assert.Same(good, assets.Good(Gifts, good.Id)));
        Assert.Null(assets.Good(Items, TimedGift));
    }

    [Theory]
    [InlineData(Gifts)]
    [InlineData(Items)]
    public void TabListsAreCachedAndReadOnly(uint tab)
    {
        var assets = Catalog();
        var goods = assets.Goods(tab);

        Assert.Same(goods, assets.Goods(tab));
        Assert.Throws<NotSupportedException>(() => ((IList<StoreGood>)goods).Clear());
    }

    [Fact]
    public void MissingAndEmptyTabsHaveNoGoods()
    {
        var assets = Catalog();

        Assert.Empty(assets.Goods((uint)ChargeType.MonthCard));
        Assert.Empty(assets.Goods(uint.MaxValue));
        Assert.Empty(new StoreAssets([], fixture.Data.Items).Goods(Gifts));
    }

    [Fact]
    public void CatalogKeepsHiddenAndTimedGoods()
    {
        var assets = Catalog();
        var goods = assets.Goods(Gifts);
        var timed = assets.Good(Gifts, TimedGift)!;
        var before = DateTimeOffset.FromUnixTimeSeconds((long)timed.OnShelfTime).AddSeconds(-1);

        Assert.Contains(goods, good => good.Id == HiddenGift);
        Assert.Contains(timed, goods);
        Assert.Empty(goods.Where(good => good.Available(before)));
        Assert.Same(goods, assets.Goods(Gifts));
    }

    [Fact]
    public void ShelfAvailabilityUsesCurrentTime()
    {
        var assets = Catalog();
        var goods = assets.Goods(Gifts);
        var timed = assets.Good(Gifts, TimedGift)!;
        var start = DateTimeOffset.FromUnixTimeSeconds((long)timed.OnShelfTime);
        var end = DateTimeOffset.FromUnixTimeSeconds((long)timed.TakeDownTime);

        Assert.Empty(goods.Where(good => good.Available(start.AddSeconds(-1))));
        Assert.Same(timed, Assert.Single(goods.Where(good => good.Available(start))));
        Assert.Same(timed, Assert.Single(goods.Where(good => good.Available(end))));
        Assert.Empty(goods.Where(good => good.Available(end.AddSeconds(1))));
    }
}
