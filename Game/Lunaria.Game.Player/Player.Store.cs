using System.Globalization;
using Google.Protobuf;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public IReadOnlyList<StoreGoodsInfo> StoreGoods(uint chargeType)
    {
        var now = UtcNow;
        return assets.Store.Goods(chargeType).Where(good => good.Available(now)).Select(good => ToStoreInfo(good, now)).ToList();
    }

    public IReadOnlyList<MoneyChargeGoodsInfo> MoneyChargeGoods() => assets.Charge.MoneyPacks
        .Select(offer => new MoneyChargeGoodsInfo {
            Id = offer.Pack.Id,
            ChargeId = offer.ChargeId,
            ItemId = offer.Pack.ItemId,
            BaseNum = offer.Pack.BaseNum,
            DoubleBonusNum = offer.Pack.DoubleBonusNum,
            BonusNum = offer.Pack.BonusNum,
            IsFirstCharge = IsFirstChargeOf(offer.ChargeId)
        })
        .ToList();

    public (int Code, RewardDelivery? Delivery) BuyStoreGoods(uint chargeType, uint id, uint count)
    {
        using var operationTime = BeginOperation();
        var now = UtcNow;

        if (assets.Store.Good(chargeType, id) is not {} good)
            return ((int)EnmTextCode.EnmTextGiftGoodsNotExsit, null);

        // Goods without a wallet price go through the charge order.
        if (good.MoneyType is not {} money || count == 0 || (ulong)good.ItemNum * count > uint.MaxValue)
            return ((int)EnmTextCode.EnmTextChargeInvalidParam, null);

        var error = CheckStoreGood(good, count, now);

        if (error != 0)
            return (error, null);

        var price = (long)good.Row.OriginalPrice * count;

        if (!Wallet.CanAfford(money, price))
            return ((int)EnmTextCode.EnmTextMoneyNotEnough, null);

        RewardDelivery? delivery = null;

        var code = Purchase([], [(money, price)], () => {
            Store.Record(good, count, now);
            delivery = GrantRewards([new ItemGrant(good.ItemId, good.ItemNum * count)], EnmItemReason.EnmItemChangeShopBuy);
            return 0;
        });

        return code != 0 ? (code, null) : (0, delivery);
    }

    private int CheckStoreGood(StoreGood good, uint count, DateTimeOffset now)
    {
        if (!good.Available(now))
            return (int)EnmTextCode.EnmTextGiftGoodsNotExsit;

        if (!MeetsStoreRequirement(good) || !NeedsTraitCopies(good))
            return (int)EnmTextCode.EnmTextStoreNotPurchasable;

        return count > StoreStock(good, now) ? (int)EnmTextCode.EnmTextGiftGoodsNotEnough : 0;
    }

    private uint StoreStock(StoreGood good, DateTimeOffset now) => Math.Min(
        good.Row.MaxCountOnce > 0 ? good.Row.MaxCountOnce : uint.MaxValue,
        Store.Remaining(good, now) ?? uint.MaxValue);

    private bool MeetsStoreRequirement(StoreGood good) => good.Row.RequirementType switch {
        StoreRequirementType.PlayerLevel => Progress.TeamLevel >= good.RequirementValue,
        StoreRequirementType.CharacterOwned => Characters.InstanceOf(good.RequirementValue) is not null,
        _ => true
    };

    /// <summary>A trait item stops being sold once the owned copies, spent or not, fill every trait of its character.</summary>
    private bool NeedsTraitCopies(StoreGood good) => good.Trait is not {} trait
                                                    || Bag.CountOf(trait.ItemId) + (ulong)Characters.All
                                                        .Where(character => assets.Constellations.CostItem(character.CharacterId) == trait.ItemId)
                                                        .Sum(character => Skills.ConstellationLevel(character.InstId)) < trait.Copies;

    private StoreGoodsInfo ToStoreInfo(StoreGood good, DateTimeOffset now)
    {
        var row = good.Row;
        var requirement = MeetsStoreRequirement(good);
        var stock = StoreStock(good, now);

        if (good.MoneyType is {} money && row.OriginalPrice > 0)
            stock = (uint)Math.Min(stock, Wallet.Balance(money) / row.OriginalPrice);

        var info = new StoreGoodsInfo {
            Id = good.Id,
            ItemId = good.ItemId,
            ItemNum = good.ItemNum,
            CurrencyType = (uint)row.CurrencyType,
            CurrencyParam = row.CurrencyParam,
            OriginalPrice = Text(row.OriginalPrice),
            OnShelfTime = good.OnShelfTime,
            TakeDownTime = good.TakeDownTime,
            LimitCountOnce = stock,
            // The client treats any other type without stock as sold out.
            LimitType = (uint)(good.IsLimited ? row.LimitType : StoreLimitType.Unlimited),
            LimitCount = good.IsLimited ? row.LimitCount : 0,
            RemainingCount = Store.Remaining(good, now) ?? 0,
            RequirementMet = requirement && NeedsTraitCopies(good)
        };

        if (!requirement)
        {
            info.RequirementType = (uint)row.RequirementType;
            info.RequirementParam.AddRange(row.RequirementParam.Select(ByteString.CopyFromUtf8));
        }

        if (row.FakeOriginalPrice > 0)
            info.FakeOriginPrice = Text(row.FakeOriginalPrice);

        return info;

        static ByteString Text(uint value) => ByteString.CopyFromUtf8(value.ToString(CultureInfo.InvariantCulture));
    }
}
