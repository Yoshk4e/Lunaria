using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private const uint HouseStockClaim = 2; // ClaimHouseIncome objective argument for Stocks.

    public (int Code, HouseInfo? Info) UnlockHouse(uint houseId)
    {
        if (assets.Houses.Get(houseId) is null) return ((int)EnmTextCode.EnmTextHouseNotExist, null);
        if (Houses.State(houseId) != EnmHouseState.Invalid) return ((int)EnmTextCode.EnmTextHouseAlreadyUnlocked, null);

        var info = Houses.Unlock(houseId, IsGlobalConditionMet);
        return info is null ? ((int)EnmTextCode.EnmTextHouseNotUnlock, null) : (0, info);
    }

    /// <summary>
    /// Puts houses on sale once their purchase condition is met. The client only requests the unlock of houses with a
    /// condition in C_HouseTable and expects the server to announce the ones in P_HouseTable.
    /// </summary>
    public void UnlockConditionedHouses(bool notify = true)
    {
        var unlocked = assets.Houses.All.Where(house => house.UnlockCondition != 0).OrderBy(house => house.Id)
            .Select(house => Houses.Unlock(house.Id, IsGlobalConditionMet)).OfType<HouseInfo>().ToArray();

        if (notify && unlocked.Length > 0)
            _changes.Add(new SCUpdateHouseInfoNtf { HouseList = { unlocked }, HouseSysInfo = Houses.ToSystemInfo() });
    }

    public (int Code, HouseInfo? Info) BuyHouse(uint houseId)
    {
        using var operationTime = BeginOperation();
        var now = UtcNow;
        var check = Houses.CheckBuy(houseId);
        if (check != 0) return (check, null);

        var house = assets.Houses.Get(houseId)!;
        if (!IsGlobalConditionMet(house.UnlockCondition) && !Houses.HasCompletedFragment(houseId))
            return ((int)EnmTextCode.EnmTextHouseNotUnlock, null);

        var wasOwned = Houses.IsOwned(houseId);
        var price = wasOwned ? 0 : house.Price;
        var currency = house.PriceMoneyType == 0 ? HouseManager.HouseCurrency : (MoneyType)house.PriceMoneyType;
        HouseInfo? info = null;

        var code = Purchase([], [((int)currency, price)], () => {
            info = Houses.MarkBought(houseId, now);
            return 0;
        });

        if (code == 0)
        {
            if (!wasOwned) Gameplay.Publish(new HousePurchased(houseId));
            NotifyHouseSystem();
        }
        return (code, info);
    }

    public (int Code, HouseInfo? Info) UpgradeHouse(uint houseId)
    {
        using var operationTime = BeginOperation();
        var now = UtcNow;
        var check = Houses.CheckUpgrade(houseId);
        if (check != 0) return (check, null);

        HouseInfo? info = null;

        var code = Purchase([], [((int)HouseManager.HouseCurrency, Houses.UpgradeCost(houseId))], () => {
            info = Houses.MarkUpgraded(houseId, now);
            return 0;
        });

        if (code == 0)
        {
            Gameplay.Publish(new HouseUpgraded(houseId));
            NotifyHouseSystem();
        }
        return (code, info);
    }

    public (int Code, RewardDelivery Delivery) ClaimHouseIncome()
    {
        using var operationTime = BeginOperation();
        var now = UtcNow;
        var check = Houses.CheckClaimIncome(now);
        if (check != 0) return (check, RewardDelivery.Empty);

        var grants = Houses.IncomeRewards(now);

        var trustRecipients = Houses.Houses.Values.Where(house => Houses.AccruedIncome(house.HouseId, now) > 0)
            .SelectMany(house => house.Characters).Distinct().ToArray();
        Houses.MarkIncomeClaimed(now);
        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.ClaimHouseIncome)
            .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.ClaimHouseIncome, HouseStockClaim)), 1);
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeHouseIncome);
        GrantActivityTrust(Resources.Tables.AffinityEventType.RealEstate, trustRecipients);
        NotifyHouseSystem();
        return (0, delivery);
    }

    public int UpgradeHouseSystem()
    {
        var code = Houses.UpgradeSystem();
        if (code == 0) NotifyHouseSystem();
        return code;
    }

    public (int Code, uint Group, RewardDelivery Delivery) ClaimHouseTargetReward()
    {
        using var operationTime = BeginOperation();
        var check = Houses.CheckTargetReward();
        if (check != 0) return (check, Houses.System.TargetGroup, RewardDelivery.Empty);

        var group = Houses.System.TargetGroup;
        var rewards = Houses.TargetRewards();
        Houses.MarkTargetClaimed();
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeHouseTargetGroupReward);
        NotifyHouseSystem();
        return (0, group, delivery);
    }

    private void NotifyHouseSystem() => _changes.Add(new SCHouseSysChangeNtf { HouseSysInfo = Houses.ToSystemInfo() });
}
