using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HouseShopSlot(uint GoodId, bool Bought = false);

public sealed record HouseShopState(uint Level, uint Experience, long RefreshDay, uint Refreshes,
    IReadOnlyList<HouseShopSlot> Stock);

public sealed partial class HouseManager
{
    private HouseShopState __tracked_shop = new(1, 0, 0, 0, []);
    [Tracked] private partial HouseShopState _shop { get; set; }

    public HouseShopState Shop => _shop;

    public void LoadShop(HouseShopState? saved)
    {
        _shop = saved ?? new(1, 0, 0, 0, []);
        var catalog = assets.Houses.Shop;
        if (_shop.Level == 0 || _shop.Level > catalog.MaxLevel ||
            _shop.Experience > catalog.Level(_shop.Level).Exp || _shop.Refreshes > catalog.MaxRefreshStep ||
            _shop.Stock.Count > catalog.Level(_shop.Level).GoodsNum ||
            _shop.Stock.Any(slot => catalog.Good(slot.GoodId) is not { } good || good.MemberLevel > _shop.Level) ||
            _shop.Stock.Select(slot => catalog.Good(slot.GoodId)?.ItemId).Distinct().Count() != _shop.Stock.Count)
            throw new InvalidDataException("Invalid saved house shop state.");

        AcceptLoadedState();
    }

    public bool AdvanceShopDay(DateTimeOffset now)
    {
        var day = GameDay.Start(now).ToUnixTimeSeconds();
        if (_shop.Stock.Count == 0 || day <= _shop.RefreshDay)
            return false;

        _shop = _shop with { RefreshDay = day, Refreshes = 0 };
        return true;
    }

    public void PrepareShop(DateTimeOffset now, Random random)
    {
        AdvanceShopDay(now);
        if (_shop.Stock.Count != 0)
            return;

        _shop = _shop with { RefreshDay = GameDay.Start(now).ToUnixTimeSeconds() };
        FillShopStock(random);
    }

    public uint ShopRefreshPrice => assets.Houses.Shop.RefreshPrice(_shop.Refreshes);

    public (PHouseShopGoodsTable? Good, bool Bought) ShopOffer(uint itemId)
    {
        foreach (var slot in _shop.Stock)
            if (assets.Houses.Shop.Good(slot.GoodId) is { } good && good.ItemId == itemId)
                return (good, slot.Bought);

        return (null, false);
    }

    public void RecordShopPurchase(PHouseShopGoodsTable good, Random random)
    {
        _shop = _shop with {
            Stock = _shop.Stock.Select(slot => slot.GoodId == good.Id ? slot with { Bought = true } : slot).ToArray()
        };
        AddShopExperience(good.Price);
        FillShopStock(random);
    }

    public void RefreshShop(Random random)
    {
        AddShopExperience(ShopRefreshPrice);
        _shop = _shop with { Refreshes = Math.Min(_shop.Refreshes + 1, assets.Houses.Shop.MaxRefreshStep), Stock = [] };
        FillShopStock(random);
    }

    private void AddShopExperience(uint spend)
    {
        var catalog = assets.Houses.Shop;
        var level = _shop.Level;
        var experience = _shop.Experience + (ulong)spend * catalog.ExperiencePercent / 100;
        while (level < catalog.MaxLevel && experience >= catalog.Level(level).Exp)
        {
            experience -= catalog.Level(level).Exp;
            level++;
        }

        _shop = _shop with { Level = level, Experience = (uint)Math.Min(experience, catalog.Level(level).Exp) };
    }

    private void FillShopStock(Random random)
    {
        var catalog = assets.Houses.Shop;
        var missing = (int)catalog.Level(_shop.Level).GoodsNum - _shop.Stock.Count;
        if (missing == 0)
            return;

        var items = _shop.Stock.Select(slot => catalog.Good(slot.GoodId)!.ItemId).ToHashSet();
        var added = catalog.DrawGoods(_shop.Level, items, missing, random).Select(id => new HouseShopSlot(id));
        _shop = _shop with { Stock = _shop.Stock.Concat(added).ToArray() };
    }

    public HouseShopMemberShip ShopMembership() => new() {
        Level = _shop.Level, Exp = _shop.Experience, RefreshCost = ShopRefreshPrice
    };

    public HouseShopInfo ShopInfo() => new() {
        MemberShip = ShopMembership(),
        GoodsList = { _shop.Stock.Select(slot => {
            var good = assets.Houses.Shop.Good(slot.GoodId)!;
            return new HouseShopGoodsInfo {
                ItemId = good.ItemId, Price = good.Price, ItemCount = good.ItemCount, IsBought = slot.Bought
            };
        }) }
    };
}
