using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCEquipmentData EquipmentData(uint page) => Equipment.Query(page);

    public SCEquipmentWear WearEquipment(ulong uid, ulong owner)
    {
        using var operationTime = BeginOperation();
        var response = Equipment.Wear(uid, owner, id => Characters.Get(id)?.Level);
        if (response.Result == 0)
            Gameplay.Publish(new VitalsChanged(new[] { owner, response.OtherOwnerUid }.Where(id => id != 0).Distinct().ToArray()));
        return response;
    }

    public SCEquipmentUnWear UnwearEquipment(ulong uid, ulong owner)
    {
        using var operationTime = BeginOperation();
        var response = Equipment.Unwear(uid, owner);
        if (response.Result == 0) Gameplay.Publish(new VitalsChanged([owner]));
        return response;
    }

    public SCEquipmentLock LockEquipment(ulong uid, bool locked)
    {
        using var operationTime = BeginOperation();
        return Equipment.SetLock(uid, locked);
    }

    private void RefreshEquipmentHolder(ulong uid)
    {
        if (Equipment.Get(uid) is { OwnerUid: not 0 } entry)
            Gameplay.Publish(new VitalsChanged([entry.OwnerUid]));
    }

    private void RetryStoredEquipment()
    {
        var changed = false;
        foreach (var stack in Bag.All().Where(stack => assets.Items.Get(stack.ItemId)
                     is { AutoUse: true, UseType: (int)ItemUseType.AddEquipment, Param.Count: > 0 }).ToArray())
        {
            uint added = 0;
            var tid = assets.Items.Get(stack.ItemId)!.Param[0];
            while (added < stack.Count && Equipment.Add(Guid, tid)) added++;
            if (added == 0) continue;
            Bag.Remove(stack.ItemId, added);
            changed = true;
        }
        if (changed) Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
    }

    public SCEquipmentRefineRsp RefineEquipment(ulong uid, IReadOnlyList<ulong> feeds, uint commonItems)
    {
        using var operationTime = BeginOperation();
        var code = Equipment.CheckRefine(uid, feeds, commonItems);
        if (code != 0) return new SCEquipmentRefineRsp { Result = code, Uid = uid };
        var cost = assets.Equipment.RefineCost(Equipment.Get(uid)!.Tid, commonItems, checked((uint)feeds.Count));
        if (!Bag.CanAfford(cost.Items))
            return new SCEquipmentRefineRsp { Result = (int)EnmTextCode.EnmTextEquipRefineItemNotEnough, Uid = uid };
        if (!Wallet.CanAfford(cost.Currency, cost.Money))
            return new SCEquipmentRefineRsp { Result = (int)EnmTextCode.EnmTextEquipRefineMoneyNotEnough, Uid = uid };
        SCEquipmentRefineRsp response = new();
        code = Purchase(cost.Items, [(cost.Currency, cost.Money)], () => {
            response = Equipment.Refine(uid, feeds, commonItems);
            return response.Result;
        }, EnmItemReason.EnmItemChangeEquipRefine);
        if (code != 0) return new SCEquipmentRefineRsp { Result = code, Uid = uid };
        RetryStoredEquipment();
        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeEquipRefine));
        RefreshEquipmentHolder(uid);
        return response;
    }

    public SCEquipmentEnchantRsp EnchantEquipment(ulong uid)
    {
        using var operationTime = BeginOperation();
        var code = Equipment.CheckEnchant(uid);
        if (code != 0) return new SCEquipmentEnchantRsp { Result = code, Uid = uid };
        var cost = assets.Equipment.EnchantCost();
        if (!Bag.CanAfford(cost.Items))
            return new SCEquipmentEnchantRsp { Result = (int)EnmTextCode.EnmTextEquipEnchantItemNotEnough, Uid = uid };
        if (!Wallet.CanAfford(cost.Currency, cost.Money))
            return new SCEquipmentEnchantRsp { Result = (int)EnmTextCode.EnmTextEquipEnchantMoneyNotEnough, Uid = uid };
        SCEquipmentEnchantRsp response = new();
        code = Purchase(cost.Items, [(cost.Currency, cost.Money)], () => {
            response = Equipment.Enchant(uid);
            return response.Result;
        }, EnmItemReason.EnmItemChangeEquipEnchant);
        if (code != 0) return new SCEquipmentEnchantRsp { Result = code, Uid = uid };
        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.MainEquipEnchantCount))
            if (UnlockAssets.FirstNumericArg(rule) is null || UnlockAssets.FirstNumericArg(rule) == Equipment.Get(uid)!.Tid)
                GlobalEvents.Record(rule.SubType, rule.Args, 1);
        RefreshGlobalUnlocks();
        if (response.Upgrade is not null) RefreshEquipmentHolder(uid);
        return response;
    }

    public SCEquipmentEnchantConfirmRsp ConfirmEquipmentEnchant(ulong uid, int index)
    {
        using var operationTime = BeginOperation();
        var response = Equipment.ConfirmEnchant(uid, index);
        if (response.Result == 0 && index >= 0) RefreshEquipmentHolder(uid);
        return response;
    }

    public EquipmentDecomposeOutcome DecomposeEquipment(IReadOnlyList<ulong> uids)
    {
        using var operationTime = BeginOperation();
        EquipmentDecomposeOutcome Reject(EnmTextCode code) => new(new SCEquipmentDecomposeRsp { Result = (int)code }, RewardDelivery.Empty);
        if (uids.Count == 0 || uids.Count > assets.Equipment.MaxDecomposeCount)
            return Reject(EnmTextCode.EnmTextWrongParam);
        if (uids.Distinct().Count() != uids.Count)
            return Reject(EnmTextCode.EnmTextEquipDecomposeEquipDuplicate);
        foreach (var uid in uids)
        {
            var code = Equipment.CheckRemovable(uid);
            if (code != 0) return Reject((EnmTextCode)code);
        }
        var grants = uids.Select(uid => Equipment.Get(uid)!).SelectMany(entry =>
                assets.Equipment.Decompose(entry.Tid, entry.Refinements, entry.TotalEnchantCount))
            .GroupBy(grant => grant.ItemId)
            .Select(group => new ItemGrant(group.Key, checked((uint)group.Sum(grant => (long)grant.Count)))).ToArray();
        Equipment.Remove(uids);
        RetryStoredEquipment();
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeEquipDecompose);
        return new EquipmentDecomposeOutcome(new SCEquipmentDecomposeRsp {
            Result = 0, RecycleItems = { grants.Select(grant => new ItemIdCount { ItemId = grant.ItemId, Count = grant.Count }) }
        }, delivery);
    }
}

public sealed record EquipmentDecomposeOutcome(SCEquipmentDecomposeRsp Response, RewardDelivery Delivery);
