using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Equipment;

public sealed partial class EquipmentManager
{
    public int CheckRefine(ulong uid, IReadOnlyList<ulong> feeds, uint commonItems)
    {
        if (Get(uid) is not { } target)
            return (int)EnmTextCode.EnmTextEquipNotExist;
        var count = (ulong)feeds.Count + commonItems;
        if (count == 0 || count > assets.RefineCostMax(target.Tid))
            return (int)EnmTextCode.EnmTextEquipRefineItemCountExceed;
        if (feeds.Distinct().Count() != feeds.Count)
            return (int)EnmTextCode.EnmTextEquipRefineCostEquipDuplicate;
        if (feeds.Contains(uid))
            return (int)EnmTextCode.EnmTextEquipRefineCannotCostSelf;
        if (count > (ulong)target.Refinements.Sum(level => (long)assets.RefineMax(target.Tid) - level))
            return (int)EnmTextCode.EnmTextEquipRefineNumExceedRestCount;
        foreach (var feedUid in feeds)
        {
            var code = CheckRemovable(feedUid);
            if (code != 0) return code;
            if (!assets.MatchingFeed(target.Tid, _equipment[feedUid].Tid))
                return (int)(assets.IsMain(target.Tid) ? EnmTextCode.EnmTextEquipRefineCostOnlySameEquip
                    : EnmTextCode.EnmTextEquipRefineCostSubEquipNotMatch);
        }
        return 0;
    }

    public SCEquipmentRefineRsp Refine(ulong uid, IReadOnlyList<ulong> feeds, uint commonItems)
    {
        var code = CheckRefine(uid, feeds, commonItems);
        if (code != 0) return new SCEquipmentRefineRsp { Result = code, Uid = uid };
        var target = _equipment[uid];
        var levels = target.Refinements.ToArray();
        for (var roll = 0u; roll < commonItems + feeds.Count; roll++)
        {
            var eligible = Enumerable.Range(0, levels.Length).Where(index => levels[index] < assets.RefineMax(target.Tid)).ToArray();
            levels[eligible[random.Next(eligible.Length)]]++;
        }
        Remove(feeds);
        _equipment[uid] = target with { Refinements = levels };
        return new SCEquipmentRefineRsp { Result = 0, Uid = uid, RefineLevelArray = { levels } };
    }

    public int CheckEnchant(ulong uid) => Get(uid) is not { } target ? (int)EnmTextCode.EnmTextEquipNotExist
        : !assets.IsMain(target.Tid) ? (int)EnmTextCode.EnmTextEquipEnchantInvalidCharacter
        : target.Candidate != 0 || target.TotalEnchantCount == uint.MaxValue ? (int)EnmTextCode.EnmTextWrongParam : 0;

    public SCEquipmentEnchantRsp Enchant(ulong uid)
    {
        var code = CheckEnchant(uid);
        if (code != 0) return new SCEquipmentEnchantRsp { Result = code, Uid = uid };
        var target = _equipment[uid];
        var count = checked(target.TotalEnchantCount + 1);
        var selected = assets.DrawEnchant(target.Tid, count, target.Enchants, random);
        var index = target.Enchants.ToList().FindIndex(slot => slot.Id == selected);
        var response = new SCEquipmentEnchantRsp { Result = 0, Uid = uid, TotalEnchantCount = count };
        if (index >= 0)
        {
            var slots = target.Enchants.ToArray();
            slots[index] = slots[index] with { Level = checked(slots[index].Level + 1) };
            _equipment[uid] = target with { Enchants = slots, TotalEnchantCount = count };
            response.Upgrade = new CmdOneEquipmentEnchant { EnchantIndex = index, EnchantId = selected, EnchantLevel = slots[index].Level };
        } else
        {
            _equipment[uid] = target with { Candidate = selected, TotalEnchantCount = count };
            response.Candidate = selected;
        }
        return response;
    }

    public SCEquipmentEnchantConfirmRsp ConfirmEnchant(ulong uid, int index)
    {
        var response = new SCEquipmentEnchantConfirmRsp { Uid = uid };
        if (Get(uid) is not { } target)
            response.Result = (int)EnmTextCode.EnmTextEquipNotExist;
        else if (!assets.IsMain(target.Tid) || target.Candidate == 0 || index < -1 || index >= assets.EnchantSlots
                 || target.Enchants.Any(slot => slot.Id == target.Candidate))
            response.Result = (int)EnmTextCode.EnmTextWrongParam;
        else
        {
            var slots = target.Enchants.ToArray();
            if (index >= 0) slots[index] = new EquipmentEnchant(target.Candidate, 0);
            _equipment[uid] = target with { Enchants = slots, Candidate = 0 };
            response.Enchant = new CmdOneEquipmentEnchant {
                EnchantIndex = index, EnchantId = index < 0 ? 0 : target.Candidate, EnchantLevel = 0
            };
        }
        return response;
    }
}
