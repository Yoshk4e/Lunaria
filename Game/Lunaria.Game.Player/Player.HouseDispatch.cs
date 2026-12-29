using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed record HouseDispatchReward(
    int Code,
    uint HouseId,
    RewardDelivery Delivery,
    IReadOnlyList<ItemGrant> Rewards,
    IReadOnlyList<ItemGrant> EffectRewards,
    HouseFragmentReward Fragment = default
);

public sealed partial class Player
{
    internal void RefreshDispatchedCharacter(ulong instanceId)
    {
        if (!Houses.Houses.Values.Any(state => state.Characters.Contains(instanceId))) return;

        SettleHouseProduction(UtcNow);
        _changes.Add(new SCUpdateHouseInfoNtf { HouseList = { Houses.ToHouseInfoList(UtcNow) }, HouseSysInfo = Houses.ToSystemInfo() });
    }

    public void SettleHouseProduction(DateTimeOffset now)
    {
        var paid = false;

        var changed = Houses.SettleProduction(now, Wallet.Balance, (currency, amount) => {
            var code = Wallet.Debit(currency, amount);
            paid |= code == 0 && amount > 0;
            return code == 0;
        });
        if (paid) Gameplay.Publish(new WalletChanged());
        if (!changed) return;

        var info = Houses.IntelInfo();

        _changes.Add(new SCIntelTimedItemOutputNtf {
            TimedItemPendingList = { info.TimedItemPendingList }, TimedOutputCharList = { info.TimedOutputCharList }
        });
        _changes.Add(new SCUpdateHouseInfoNtf { HouseList = { Houses.ToHouseInfoList(now) }, HouseSysInfo = Houses.ToSystemInfo() });
    }

    public (int Code, HouseInfo? Info) DispatchHouse(uint house, IReadOnlyList<ulong> characters)
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var code = Houses.CheckDispatch(house, characters);
        if (code != 0) return (code, null);

        var info = Houses.Dispatch(house, characters, UtcNow);
        NotifyHouseSystem();
        return (0, info);
    }

    public (int Code, HouseInfo? Info) ExitHouseDispatch(uint house)
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var info = Houses.ExitDispatch(house, UtcNow);
        if (info is null) return ((int)EnmTextCode.EnmTextHouseNoDispatchChar, null);

        NotifyHouseSystem();
        return (0, info);
    }

    public HouseDispatchReward ClaimHouseDispatch(uint house)
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var check = Houses.CheckDispatchReward(house, UtcNow);
        if (check != 0) return new(check, house, RewardDelivery.Empty, [], []);

        var rewards = Houses.DispatchRewards(house);
        var extra = Houses.DispatchExtraRewards(house);
        var drop = assets.HouseDispatch.RollFragment(house, RandomSources.Loot);
        Houses.ExitDispatch(house, UtcNow);
        var fragment = drop is null ? default : AddHouseFragment(drop.FragmentId, drop.Count);
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeHouseDispatchReward);
        var effects = GrantRewards(extra, EnmItemReason.EnmItemChangeHouseDispatchRewardByEffect);
        NotifyHouseSystem();
        return new(0, house, delivery with { Presentation = delivery.Presentation.Concat(effects.Presentation).ToArray() },
            rewards, extra, fragment);
    }

    private HouseFragmentReward AddHouseFragment(uint id, uint count)
    {
        var result = Houses.AddFragment(id, count);
        if (result.UnlockedHouseId != 0)
        {
            var unlocked = Houses.ToHouseInfoList(UtcNow).Single(info => info.HouseId == result.UnlockedHouseId);
            _changes.Add(new SCUpdateHouseInfoNtf { HouseList = { unlocked }, HouseSysInfo = Houses.ToSystemInfo() });
        }
        return result;
    }

    public SCIntelCenterInfoRsp IntelCenterInfo()
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        return Houses.IntelInfo();
    }

    public (int Code, IReadOnlyList<IntelBuildingIncome> Details, RewardDelivery Delivery) ClaimIntelIncome()
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var check = Houses.CheckIntelClaim(UtcNow);
        if (check != 0) return (check, [], RewardDelivery.Empty);

        var details = Houses.IntelIncome();
        var item = assets.Items.CurrencyItemFor((int)MoneyType.IntelCoin)!.Value;

        var grants = details.SelectMany(detail => detail.TimedItems.Select(value => new ItemGrant(value.ItemId, value.Count))
            .Concat(detail.Income > 0 ? [new ItemGrant(item, detail.Income)] : [])).ToArray();
        Houses.MarkIntelClaimed(UtcNow);
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeHouseTimedOutputClaim);
        var info = Houses.IntelInfo();

        _changes.Add(new SCIntelTimedItemOutputNtf
            { TimedItemPendingList = { info.TimedItemPendingList }, TimedOutputCharList = { info.TimedOutputCharList } });
        _changes.Add(new SCUpdateHouseInfoNtf { HouseList = { Houses.ToHouseInfoList(UtcNow) }, HouseSysInfo = Houses.ToSystemInfo() });
        return (0, details, delivery);
    }

    public (int Code, RewardDelivery Delivery, IReadOnlyList<ItemGrant> Rewards) UpgradeIntelCenter()
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var check = Houses.CheckIntelUpgrade();
        if (check != 0) return (check, RewardDelivery.Empty, []);

        var rewards = Houses.UpgradeIntel();
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeHouseTargetGroupReward);
        _changes.Add(new SCIntelCoinEarnedNtf { TotalIntelCoinEarned = Houses.System.IntelExperience });
        return (0, delivery, rewards);
    }
}
