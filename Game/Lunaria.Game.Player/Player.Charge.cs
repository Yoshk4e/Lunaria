using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private readonly TrackedSet<uint> __tracked_boughtMoneyPacks = [];
    [Tracked] private partial TrackedSet<uint> _boughtMoneyPacks { get; }

    public IReadOnlyCollection<uint> BoughtMoneyPacks => _boughtMoneyPacks;

    // The client numbers its orders from 1 at every launch, so a receipt only means something within one session.
    [Untracked]
    private readonly Dictionary<uint, ChargeReceipt> _chargeReceipts = [];

    public ChargeOrderOutcome BuyChargeGoods(uint goodsId, uint requestId)
    {
        if (requestId != 0 && _chargeReceipts.TryGetValue(requestId, out var previous))
            return previous.GoodsId == goodsId ?
                new ChargeOrderOutcome(0, goodsId, previous.Currency, previous.Price, null) :
                new ChargeOrderOutcome((int)EnmTextCode.EnmTextSdkGoodsNotFound, goodsId, "", 0, null);

        var outcome = PurchaseChargeGoods(goodsId);

        if (requestId != 0 && outcome.Code == 0)
            _chargeReceipts.Add(requestId, new ChargeReceipt(goodsId, outcome.Currency, outcome.Price));
        return outcome;
    }

    private ChargeOrderOutcome PurchaseChargeGoods(uint goodsId)
    {
        using var operationTime = BeginOperation();
        var now = UtcNow;
        var offer = assets.Charge.Offer(goodsId, !_boughtMoneyPacks.Contains(goodsId), assets.Policy.MonthCardBindDiamondPrice);

        if (offer is null)
            return new ChargeOrderOutcome((int)EnmTextCode.EnmTextSdkGoodsNotFound, goodsId, "", Price: 0, Delivery: null);

        if (offer.MonthCard is {} renewal)
        {
            var error = MonthCards.CanBuy(renewal.Card.Id, now);
            if (error != 0) return new ChargeOrderOutcome(error, goodsId, offer.Currency, offer.Price, Delivery: null);
        }

        var bigMonth = offer.Row.ChargeType == ChargeType.BigMonthCard ? CurrentBigMonthCard() : null;

        if (offer.Row.ChargeType == ChargeType.BigMonthCard)
        {
            var error = bigMonth is null ?
                (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen :
                BigMonthCards.CheckGrade(bigMonth.Row.Id, offer.Row.SubId, now);
            if (error != 0) return new ChargeOrderOutcome(error, goodsId, offer.Currency, offer.Price, Delivery: null);
        }

        if (offer.Row.ChargeType == ChargeType.CumulativeSignGift)
        {
            var error = SignGifts.CheckPurchase(offer.Row.SubId);
            if (error != 0) return new ChargeOrderOutcome(error, goodsId, offer.Currency, offer.Price, Delivery: null);
        }

        var gift = offer.Row.ChargeType == ChargeType.StoreGift ? assets.Store.Charged(offer.Row) : null;

        if (gift is not null)
        {
            var error = CheckStoreGood(gift, count: 1, now);
            if (error != 0) return new ChargeOrderOutcome(error, goodsId, offer.Currency, offer.Price, Delivery: null);
        }

        RewardDelivery? delivery = null;

        var code = Purchase(
            [],
            [((int)MoneyType.BindDiamond, offer.Price)],
            () => {
                if (offer.MonthCard is {} card)
                {
                    var purchase = MonthCards.Buy(card.Card.Id, now);
                    if (purchase.Result != 0) return purchase.Result;

                    _changes.Add(new SCMonthCardDeliverNtf { Card = MonthCards.CardData(card.Card.Id) });

                    foreach (var notification in DeliverMonthCardReward(card.Card.Id, purchase.Daily))
                        _changes.Add(notification);
                    delivery = GrantRewards(purchase.Immediate, EnmItemReason.EnmItemChangeMonthcardCharge);
                } else if (bigMonth is not null)
                {
                    BigMonthCards.BuyGrade(bigMonth, offer.Row.SubId);
                    var grants = offer.Row.SubId == bigMonth.Row.LowChargeId ? [] : assets.BigMonthCards.PrimeRewards(bigMonth.Row.Id);
                    delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeBigMonthCardPrime);
                    _changes.Add(new SCBigMonthCardDataNtf { Data = BigMonthCards.Query(bigMonth.Row.Id) });
                } else if (offer.Row.ChargeType == ChargeType.CumulativeSignGift)
                {
                    delivery = DeliverSignGift(offer.Row.SubId);
                } else if (gift is not null)
                {
                    Store.Record(gift, count: 1, now);
                    delivery = GrantRewards(offer.Delivery, EnmItemReason.EnmItemChangeShopBuy);
                } else
                {
                    delivery = GrantRewards(offer.Delivery, EnmItemReason.EnmItemChangeMonthcardCharge);
                    _boughtMoneyPacks.Add(goodsId);
                }

                return 0;
            });

        return code != 0 ?
            new ChargeOrderOutcome(code, goodsId, offer.Currency, offer.Price, Delivery: null) :
            new ChargeOrderOutcome(Code: 0, goodsId, offer.Currency, offer.Price, delivery);
    }

    public bool IsFirstChargeOf(uint goodsId) => !_boughtMoneyPacks.Contains(goodsId);

    internal void LoadChargePurchases(IEnumerable<uint> boughtMoneyPacks)
    {
        using var operationTime = BeginOperation();
        _boughtMoneyPacks.Clear();

        foreach (var goodsId in boughtMoneyPacks)
        {
            if (assets.Charge.Offered.Any(good => good.Id == goodsId && good.ChargeType == ChargeType.ChargeMoney))
                _boughtMoneyPacks.Add(goodsId);
        }
    }

    private sealed record ChargeReceipt(uint GoodsId, string Currency, uint Price);

    public readonly record struct ChargeOrderOutcome(
        int Code,
        uint GoodsId,
        string Currency,
        uint Price,
        RewardDelivery? Delivery
    );
}
