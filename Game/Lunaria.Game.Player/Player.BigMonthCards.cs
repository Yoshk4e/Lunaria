using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private BigMonthCardPeriod? CurrentBigMonthCard()
    {
        BigMonthCards.Refresh(UtcNow);
        var period = assets.BigMonthCards.Active(UtcNow);

        if (period is not null)
            BigMonthCards.ReconcilePeriod(period.Row.Id,
                (type, args) => GlobalEvents.Progress(type, args, CurrentGlobalProgress), BigMonthCardFeature);
        return period;
    }

    private bool BigMonthCardFeature(uint feature) => feature == 0 || GlobalEvents.FeatureMet(feature, CurrentGlobalProgress);

    private RewardDelivery DeliverBigMonthCardGrade(BigMonthCardPeriod period, uint subId)
    {
        BigMonthCards.BuyGrade(period, subId);
        var grants = subId == period.Row.LowChargeId ? [] : assets.BigMonthCards.PrimeRewards(period.Row.Id);
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeBigMonthCardPrime);
        _changes.Add(new SCBigMonthCardDataNtf { Data = BigMonthCards.Query(period.Row.Id, BigMonthCardFeature) });
        return delivery;
    }

    private int RedeemBigMonthCardVoucher(uint itemId, uint expireTime)
    {
        if (CurrentBigMonthCard() is not { } period) return (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen;

        var subId = assets.BigMonthCards.VoucherSubId(itemId);
        if (subId == 0 || subId != period.Row.LowChargeId && subId != period.Row.HighChargeId)
            return (int)EnmTextCode.EnmTextBigMonthCardGoodsInvalid;

        var code = BigMonthCards.CheckGrade(period.Row.Id, subId, UtcNow);
        if (code != 0) return code;
        if (Bag.Remove(itemId, 1, expireTime) != 0) return (int)EnmTextCode.EnmTextItemNotEnough;

        foreach (var notification in DeliverBigMonthCardGrade(period, subId).Presentation)
            _changes.Add(notification);

        return 0;
    }

    internal void RecordBigMonthCardAttendance()
    {
        foreach (var rule in assets.BigMonthCards.Requirements.Where(row => row.SubType == GlobalEventSub.PlayerLoginDays)
                     .DistinctBy(row => UnlockAssets.Key(row.SubType, row.Args)))
            BigMonthCards.Record(rule, 1, UtcNow, BigMonthCardFeature);
    }

    public SCBigMonthCardPeriodRsp BigMonthCardPeriodData()
    {
        using var operation = BeginOperation();
        if (CurrentBigMonthCard() is not {} period) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen };

        return new() {
            Period = new() {
                PeriodId = period.Row.Id, StartTime = checked((uint)period.Start.ToUnixTimeSeconds()),
                EndTime = checked((uint)period.End.ToUnixTimeSeconds()), BuyEndTime = checked((uint)period.BuyEnd.ToUnixTimeSeconds()),
                Grade = BigMonthCards.State(period.Row.Id).Grade
            }
        };
    }

    public SCBigMonthCardDataRsp BigMonthCardData()
    {
        using var operation = BeginOperation();

        return CurrentBigMonthCard() is {} period ?
            new() { Data = BigMonthCards.Query(period.Row.Id, BigMonthCardFeature) } :
            new() { Result = (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen };
    }

    public SCBigMonthCardBuyLevelRsp BuyBigMonthCardLevels(uint count)
    {
        using var operation = BeginOperation();
        if (CurrentBigMonthCard() is not {} period) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen };

        var code = BigMonthCards.CheckLevels(period.Row.Id, count);
        if (code != 0) return new() { Result = code };

        var item = assets.BigMonthCards.BuyLevelItem;
        var cost = (ulong)assets.BigMonthCards.BuyLevelCost * count;
        if (cost > uint.MaxValue) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardLevelInvalid };

        IReadOnlyList<ItemGrant> items = assets.Items.MoneyTypeOf(item) is null ? [new(item, (uint)cost)] : [];
        IReadOnlyList<(int MoneyType, long Amount)> prices = assets.Items.MoneyTypeOf(item) is {} money ? [(money, (long)cost)] : [];

        code = Purchase(items, prices, () => {
            BigMonthCards.BuyLevels(period.Row.Id, count);
            return 0;
        }, EnmItemReason.EnmItemChangeBigMonthCardLevelBuy);
        return new() { Result = code, Data = code == 0 ? BigMonthCards.Query(period.Row.Id, BigMonthCardFeature) : null };
    }

    public SCBigMonthCardClaimAwardRsp ClaimBigMonthCardRewards(uint level, bool all)
    {
        using var operation = BeginOperation();
        if (CurrentBigMonthCard() is not {} period) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen };

        var claim = BigMonthCards.ClaimRewards(period.Row.Id, level, all);

        var reply = new SCBigMonthCardClaimAwardRsp {
            Result = claim.Result, ClaimAuto = all, Level = { claim.Levels },
            Awarded = { claim.Items.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }, TrickTrigger = false
        };
        if (claim.Result != 0) return reply;

        var delivery = GrantRewards(claim.Items, EnmItemReason.EnmItemChangeBigMonthCardAward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        _changes.Add(new SCBigMonthCardDataNtf { Data = BigMonthCards.Query(period.Row.Id, BigMonthCardFeature) });
        return reply;
    }

    public SCBigMonthCardClaimEventExpRsp ClaimBigMonthCardEvents(uint id, bool all)
    {
        using var operation = BeginOperation();
        if (CurrentBigMonthCard() is not {} period) return new() { Result = (int)EnmTextCode.EnmTextBigMonthCardPeriodNotOpen };

        var reply = BigMonthCards.ClaimEvents(period.Row.Id, id, all, BigMonthCardFeature);
        if (reply.Result == 0) _changes.Add(new SCBigMonthCardDataNtf { Data = BigMonthCards.Query(period.Row.Id, BigMonthCardFeature) });
        return reply;
    }

    public SCMonthlyCardRewardStatusRSP MonthlyPurchaseRewardData()
    {
        using var operation = BeginOperation();

        return new() {
            RewardState = BigMonthCards.Save.MonthlyPurchaseRewardClaimed,
            SmallCardBought = MonthCards.Cards.Values.Any(card => card.OverdueAt > UtcNow),
            BigCardBought = CurrentBigMonthCard() is {} period && BigMonthCards.State(period.Row.Id).Grade != EnmBigMonthCardGrade.None
        };
    }

    public SCMonthlyCardRewardClaimRsp ClaimMonthlyPurchaseReward()
    {
        using var operation = BeginOperation();
        var data = MonthlyPurchaseRewardData();

        var code = !assets.MonthlyPurchaseRewards.IsOpen(UtcNow) ? EnmTextCode.EnmTextMiniMonthlyCardRewardNotOpen
            : data.RewardState ? EnmTextCode.EnmTextMiniMonthlyCardRewardAlreadyClaimed
            : !data.SmallCardBought || !data.BigCardBought ? EnmTextCode.EnmTextMiniMonthlyCardRewardNotEligible : (EnmTextCode)0;

        if (code == 0)
        {
            BigMonthCards.ClaimMonthlyPurchaseReward();
            var delivery = GrantRewards(assets.MonthlyPurchaseRewards.Rewards, EnmItemReason.EnmItemChangeMiniMonthlyCardReward);
            foreach (var message in delivery.Presentation) _changes.Add(message);
        }

        return new() {
            Result = (int)code, RewardState = BigMonthCards.Save.MonthlyPurchaseRewardClaimed,
            SmallCardBought = data.SmallCardBought, BigCardBought = data.BigCardBought
        };
    }
}
