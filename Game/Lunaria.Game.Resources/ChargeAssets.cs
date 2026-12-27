using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record ChargeGood(
    PChargeTable Row,
    string Currency,
    uint Price,
    IReadOnlyList<ItemGrant> Delivery,
    MonthCardDelivery? MonthCard
);

public sealed record MonthCardDelivery(PMonthCardTable Card, IReadOnlyList<ItemGrant> Immediate, IReadOnlyList<ItemGrant> Daily);

/// <summary>Local checkout uses bind diamonds or is free, by policy. Native charge IDs and deliveries come from the 1.0 catalog.</summary>
public sealed class ChargeAssets
{
    private readonly Dictionary<uint, PMonthCardTable> _cards;
    private readonly Dictionary<uint, PChargeTable> _goods;
    private readonly Dictionary<uint, PNewChargeMoneyTable> _moneyPacks;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _immediate;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _daily;
    private readonly IReadOnlyDictionary<uint, uint> _bigMonthPrices;
    private readonly SignGiftAssets _signGifts;
    private readonly IReadOnlyDictionary<uint, uint> _signGiftPrices;
    private readonly StoreAssets _store;
    private readonly IReadOnlyDictionary<uint, uint> _storeGiftPrices;

    public ChargeAssets(
        IReadOnlyDictionary<string, PChargeTable> goods,
        IReadOnlyDictionary<string, PNewChargeMoneyTable> moneyPacks,
        IReadOnlyDictionary<string, PMonthCardTable> cards,
        ItemAssets items,
        IReadOnlyDictionary<uint, uint> bigMonthPrices,
        SignGiftAssets signGifts,
        IReadOnlyDictionary<uint, uint> signGiftPrices,
        StoreAssets store,
        IReadOnlyDictionary<uint, uint> storeGiftPrices,
        ChargeCheckout checkout
    )
    {
        _cards = cards.Values.ToDictionary(row => row.Id);
        _goods = goods.Values.ToDictionary(row => row.Id);
        _moneyPacks = moneyPacks.Values.ToDictionary(row => row.Id);
        _bigMonthPrices = bigMonthPrices;
        _signGifts = signGifts;
        _signGiftPrices = signGiftPrices;
        _store = store;
        _storeGiftPrices = storeGiftPrices;
        IsFree = checkout == ChargeCheckout.Free;

        if (_bigMonthPrices.Any(pair =>
                pair.Value == 0 || !_goods.TryGetValue(pair.Key, out var good) || good.ChargeType != ChargeType.BigMonthCard))
            throw new ResourceException("Gameplay policy", "Invalid prepaid battle-pass offer");

        if (_signGiftPrices.Any(pair => pair.Value == 0 || !_goods.TryGetValue(pair.Key, out var good)
                                                        || good.ChargeType != ChargeType.CumulativeSignGift || !signGifts.Contains(good.SubId)))
            throw new ResourceException("Gameplay policy", "Invalid sign-in gift offer");

        if (_storeGiftPrices.Any(pair => pair.Value == 0 || !_goods.TryGetValue(pair.Key, out var good)
                                                         || good.ChargeType != ChargeType.StoreGift || store.Charged(good) is null))
            throw new ResourceException("Gameplay policy", "Invalid store gift offer");

        _immediate = _cards.Values.ToDictionary(row => row.Id, row => RewardStrings.Parse(row.Id, row.OnceRewards));
        _daily = _cards.Values.ToDictionary(row => row.Id, row => RewardStrings.Parse(row.Id, row.DailyRewards));

        foreach (var grant in _immediate.Values.Concat(_daily.Values).SelectMany(grants => grants))
            if (!items.Exists(grant.ItemId))
                throw new ResourceException("P_MonthCardTable.json", $"unknown reward item {grant.ItemId}");

        foreach (var pack in _moneyPacks.Values)
            if (!items.Exists(pack.ItemId) || pack.BaseNum == 0)
                throw new ResourceException("P_NewChargeMoneyTable.json", $"invalid money pack {pack.Id}");
    }

    /// <summary>Free checkout delivers every offer without debiting anything.</summary>
    public bool IsFree { get; private init; }

    public IReadOnlyList<PChargeTable> Offered => _goods.Values.Where(Fulfillable).OrderBy(row => row.Id).ToArray();

    public ChargeGood? Offer(uint goodsId, bool firstPurchase, uint monthCardPrice)
    {
        if (!_goods.TryGetValue(goodsId, out var row) || !Fulfillable(row))
            return null;

        var offer = PricedOffer(row, firstPurchase, monthCardPrice);
        return IsFree ? offer with { Price = 0 } : offer;
    }

    private ChargeGood PricedOffer(PChargeTable row, bool firstPurchase, uint monthCardPrice)
    {
        if (row.ChargeType == ChargeType.ChargeMoney)
        {
            var pack = _moneyPacks[row.SubId];
            var bonus = firstPurchase ? pack.DoubleBonusNum : pack.BonusNum;

            return new ChargeGood(row, "GEM", pack.BaseNum,
                [new ItemGrant(pack.ItemId, checked(pack.BaseNum + bonus))], null);
        }

        if (row.ChargeType == ChargeType.BigMonthCard)
            return new ChargeGood(row, "GEM", _bigMonthPrices.GetValueOrDefault(row.Id), [], null);

        if (row.ChargeType == ChargeType.CumulativeSignGift)
            return new ChargeGood(row, "GEM", _signGiftPrices.GetValueOrDefault(row.Id), [], null);

        if (row.ChargeType == ChargeType.StoreGift)
        {
            var gift = _store.Charged(row)!;
            return new ChargeGood(row, "GEM", _storeGiftPrices.GetValueOrDefault(row.Id), [new ItemGrant(gift.ItemId, gift.ItemNum)], null);
        }

        var card = _cards[row.SubId];

        return new ChargeGood(row, "GEM", monthCardPrice, ImmediateRewards(card.Id),
            new MonthCardDelivery(card, ImmediateRewards(card.Id), DailyRewards(card.Id)));
    }

    public ChargeType? TypeOf(uint goodsId) => _goods.GetValueOrDefault(goodsId)?.ChargeType;

    /// <summary>The money packs in client order, with the charge that sells each one.</summary>
    public IEnumerable<(uint ChargeId, PNewChargeMoneyTable Pack)> MoneyPacks => _goods.Values
        .Where(row => row.ChargeType == ChargeType.ChargeMoney && Fulfillable(row))
        .Select(row => (row.Id, _moneyPacks[row.SubId]))
        .OrderBy(offer => offer.Item2.Id);

    public PMonthCardTable? MonthCardOf(uint cardId) => _cards.GetValueOrDefault(cardId);
    public IReadOnlyCollection<PMonthCardTable> MonthCards => _cards.Values;
    public IReadOnlyList<ItemGrant> ImmediateRewards(uint cardId) => _immediate[cardId];
    public IReadOnlyList<ItemGrant> DailyRewards(uint cardId) => _daily[cardId];

    private bool Fulfillable(PChargeTable row) => row.ChargeType switch {
        ChargeType.ChargeMoney => _moneyPacks.ContainsKey(row.SubId),
        ChargeType.MonthCard => _cards.ContainsKey(row.SubId),
        ChargeType.BigMonthCard => IsFree || _bigMonthPrices.ContainsKey(row.Id),
        ChargeType.CumulativeSignGift => IsFree ? _signGifts.Contains(row.SubId) : _signGiftPrices.ContainsKey(row.Id),
        ChargeType.StoreGift => IsFree ? _store.Charged(row) is not null : _storeGiftPrices.ContainsKey(row.Id),
        _ => false
    };
}
