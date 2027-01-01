using Lunaria.Game.Motives;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    /// <summary>Motive items ever obtained, including those since consumed or still waiting in the bag.</summary>
    private HashSet<uint> ObtainedMotives() => Profiles.State.MotiveTypes.Concat(Motives.All.Select(motive => motive.ItemId))
        .Concat(Bag.Obtained.Where(item => assets.Items.ItemTypeOf(item) == ItemAssets.MotiveItemType)).ToHashSet();

    private void RetryStoredMotives(DateTimeOffset now)
    {
        if (Motives.Count >= Motives.Capacity) return;

        var stored = Bag.All().Where(stack => assets.Items.Get(stack.ItemId) is { AutoUse: true })
            .Select(stack => new ItemGrant(stack.ItemId, stack.Count)).ToArray();
        var changed = false;

        foreach (var grant in stored)
        {
            if (assets.Items.MotiveOf(grant.ItemId) is not {} motiveId) continue;
            uint added = 0;

            while (added < grant.Count && Motives.Add(Guid, motiveId, checked((ulong)now.ToUnixTimeMilliseconds())).Ok)
                added++;
            if (added == 0) continue;

            Bag.Remove(grant.ItemId, added);
            changed = true;
            // The item was counted when stored. Count equipment acquisition now.
            Gameplay.Publish(new MotiveAcquired(motiveId, added));
        }
        if (changed) Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
    }

    public int EquipMotive(ulong motiveUniq, ulong charInstId)
    {
        using var operationTime = BeginOperation();

        if (Motives.Get(motiveUniq) is null)
            return (int)EnmTextCode.EnmTextMotiveUidInvalid;

        if (Characters.Get(charInstId) is null)
            return (int)EnmTextCode.EnmTextCharacterNotExist;

        var holder = Motives.Get(motiveUniq)!.EquipedTarget;
        var previous = Characters.Get(charInstId)!.MotiveUniqId;

        if (holder == charInstId && previous == motiveUniq)
            return 0;

        // The client's Switch (c_UMG_Character_Weapon_Content) sends only this equip: it neither unequips the
        // character's current motive nor, after its "equipped by" confirmation, the other holder's. Replace both.
        var touched = new List<ulong> { charInstId };

        if (previous != 0)
        {
            Characters.ForceClearMotiveSlot(charInstId);
            Motives.ForceClearEquip(previous);
        }

        if (holder != 0)
        {
            if (Characters.Get(holder)?.MotiveUniqId == motiveUniq) Characters.ForceClearMotiveSlot(holder);
            Motives.ForceClearEquip(motiveUniq);
            if (holder != charInstId) touched.Add(holder);
        }

        var code = Characters.EquipMotive(charInstId, motiveUniq);

        if (code != 0)
            return code;

        code = Motives.ApplyEquip(motiveUniq, charInstId);

        if (code != 0)
        {
            Characters.ForceClearMotiveSlot(charInstId);
            return code;
        }

        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
        Gameplay.Publish(new VitalsChanged(touched));
        RefreshGlobalUnlocks();
        return 0;
    }

    public int UnequipMotive(ulong motiveUniq, ulong charInstId)
    {
        using var operationTime = BeginOperation();

        if (Motives.Get(motiveUniq) is null)
            return (int)EnmTextCode.EnmTextMotiveUidInvalid;

        if (Characters.Get(charInstId) is null)
            return (int)EnmTextCode.EnmTextCharacterNotExist;

        var code = Motives.CheckUnequip(motiveUniq, charInstId);

        if (code != 0)
            return code;

        if (Characters.Get(charInstId)!.MotiveUniqId != motiveUniq)
            return (int)EnmTextCode.EnmTextMotiveUidInvalid;

        code = Characters.UnequipMotive(charInstId, motiveUniq);

        if (code != 0)
            return code;

        code = Motives.ApplyUnequip(motiveUniq, charInstId);

        if (code != 0)
        {
            Characters.EquipMotive(charInstId, motiveUniq);
            return code;
        }

        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
        Gameplay.Publish(new VitalsChanged([charInstId]));
        return 0;
    }

    public int SetMotiveLock(ulong motiveUniq, bool locked)
    {
        using var operationTime = BeginOperation();
        var code = Motives.SetLocked(motiveUniq, locked);
        if (code == 0) Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeMotiveLockOrUnlock));
        return code;
    }

    public SCMotiveChangeSkinRsp ChangeMotiveSkin(ulong id, uint skin)
    {
        using var operationTime = BeginOperation();
        var code = Motives.ChangeSkin(id, skin);

        if (code == 0)
            Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
        return new SCMotiveChangeSkinRsp { Result = code, MotiveUniqId = id, SkinId = Motives.SkinOf(id) };
    }

    public MotiveLevelOutcome LevelUpMotive(
        ulong motiveUniq,
        IReadOnlyList<ItemGrant> items,
        IReadOnlyList<ulong> feedUniqs
    )
    {
        using var operationTime = BeginOperation();

        if (Motives.Get(motiveUniq) is not {} target)
            return MotiveLevelOutcome.Rejected((int)EnmTextCode.EnmTextMotiveUidInvalid);

        MotiveLevelOutcome Reject(int code) => new(code, target.Level, target.Level, []) { Exp = target.Exp };

        var cap = assets.Motives.LevelCap(target.MotiveId, target.BreakLevel);

        if (target.Level >= cap)
        {
            var max = assets.Motives.MaxLevel(target.MotiveId);
            var full = cap >= max ? (int)EnmTextCode.EnmTextMotiveLevelReachedMax : (int)EnmTextCode.EnmTextMotiveNeedBreak;
            return Reject(full);
        }

        var input = MotiveLevelInput(target, items, feedUniqs);

        if (input.Result != 0)
            return Reject(input.Result);

        var total = input.Exp;

        var oldLevel = target.Level;
        var money = assets.Motives.LevelUpMoney(target.MotiveId, target.Level, target.Exp, (uint)total, cap);
        var granted = MotiveExpResult.Rejected((int)EnmTextCode.EnmTextWrongParam);

        var paid = Purchase(items, [(assets.Motives.LevelCurrency, money)], () => {
            var consumed = Motives.ConsumeFeedsForLevel(motiveUniq, feedUniqs, out _);

            if (consumed != 0)
                return consumed;

            granted = Motives.GrantExp(motiveUniq, (uint)total);
            return granted.Code;
        }, EnmItemReason.EnmItemChangeMotiveLevelUp);

        if (paid != 0)
            return Reject(paid);

        var recycle = Motives.ExpToMaterials(granted.Dropped);
        RetryStoredMotives(UtcNow);
        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeMotiveLevelUp));
        RefreshMotiveHolder(motiveUniq);
        RefreshGlobalUnlocks();

        return new MotiveLevelOutcome(Code: 0, oldLevel, granted.NewLevel, recycle) {
            Exp = Motives.Get(motiveUniq)!.Exp,
            Delivery = recycle.Count > 0 ? GrantRewards(recycle, EnmItemReason.EnmItemChangeMotiveLevelUpRecycle) : RewardDelivery.Empty
        };
    }

    private (int Result, uint Exp) MotiveLevelInput(MotiveState target, IReadOnlyList<ItemGrant> items, IReadOnlyList<ulong> feeds)
    {
        // The client limits the material lines, not the quantity of each one.
        var count = items.Count + feeds.Count;

        if (count == 0 || count > assets.Motives.MaxCostCount || assets.Motives.IsSouvenir(target.MotiveId))
            return ((int)EnmTextCode.EnmTextMotiveLevelupItemInvalid, 0);

        var (code, states) = Motives.CheckFeedsForLevel(target.UniqId, feeds);

        if (code != 0)
            return (code, 0);

        ulong exp = (ulong)states.Sum(state => (long)Motives.FedValue(state));

        foreach (var item in items)
        {
            var value = Motives.ItemExpValue(item.ItemId);

            if (item.Count == 0 || value == 0)
                return ((int)EnmTextCode.EnmTextMotiveLevelupItemInvalid, 0);

            exp += (ulong)item.Count * value;
        }
        return exp == 0 || exp > uint.MaxValue - target.Exp ? ((int)EnmTextCode.EnmTextMotiveLevelupItemInvalid, 0) : (0, (uint)exp);
    }

    public MotiveBreakOutcome BreakMotive(ulong motiveUniq)
    {
        using var operationTime = BeginOperation();
        var code = Motives.CheckBreak(motiveUniq, Progress.WorldLevel);

        if (code != 0)
        {
            var current = Motives.Get(motiveUniq);
            return new MotiveBreakOutcome(code, current?.BreakLevel ?? 0, current?.BreakLevel ?? 0);
        }

        var step = Motives.NextBreak(motiveUniq)!;
        var oldBreak = Motives.Get(motiveUniq)!.BreakLevel;

        var purchase = Purchase(step.CostItems, [(assets.Motives.BreakCurrency, (long)step.CostCurrency)],
            () => Motives.ApplyBreak(motiveUniq, Progress.WorldLevel),
            EnmItemReason.EnmItemChangeMotiveBreak);

        if (purchase != 0)
            return new MotiveBreakOutcome(purchase, oldBreak, oldBreak);

        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeMotiveBreak));
        RefreshMotiveHolder(motiveUniq);
        var next = Motives.Get(motiveUniq)!.BreakLevel;
        return new MotiveBreakOutcome(Code: 0, oldBreak, next);
    }

    public MotiveRefineOutcome RefineMotive(ulong motiveUniq, IReadOnlyList<ulong> feeds)
    {
        using var operationTime = BeginOperation();
        var (code, oldRefine, newRefine) = Motives.RefineUp(motiveUniq, feeds);
        if (code == 0) RetryStoredMotives(UtcNow);
        if (code == 0) Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeMotiveRefineUp));
        if (code == 0) RefreshMotiveHolder(motiveUniq);
        return new MotiveRefineOutcome(code, oldRefine, newRefine);
    }

    public MotiveDecomposeOutcome DecomposeMotives(IReadOnlyList<ulong> uniqs)
    {
        using var operationTime = BeginOperation();
        var (code, removed) = Motives.Decompose(uniqs);

        if (code != 0)
            return MotiveDecomposeOutcome.Rejected(code);

        IReadOnlyList<ItemGrant> recycle = removed.SelectMany(state => assets.Motives.DecomposeRewards(state.MotiveId)!)
            .GroupBy(grant => grant.ItemId)
            .Select(group => new ItemGrant(group.Key, checked((uint)group.Sum(grant => (long)grant.Count)))).ToArray();
        RetryStoredMotives(UtcNow);
        if (recycle.Count == 0) Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeDecomposeMotives));

        return new MotiveDecomposeOutcome(Code: 0, recycle) {
            Delivery = recycle.Count > 0 ? GrantRewards(recycle, EnmItemReason.EnmItemChangeDecomposeMotives) : RewardDelivery.Empty
        };
    }
}

public sealed record MotiveLevelOutcome(int Code, uint OldLevel, uint NewLevel, IReadOnlyList<ItemGrant> Recycle)
{
    public uint Exp { get; init; }
    public RewardDelivery Delivery { get; init; } = RewardDelivery.Empty;
    public bool Ok => Code == 0;
    public static MotiveLevelOutcome Rejected(int code) => new(code, OldLevel: 0, NewLevel: 0, []);
}

public sealed record MotiveBreakOutcome(int Code, uint OldBreakLevel, uint NewBreakLevel)
{
    public bool Ok => Code == 0;
}

public sealed record MotiveRefineOutcome(int Code, uint OldRefine, uint NewRefine)
{
    public bool Ok => Code == 0;
}

public sealed record MotiveDecomposeOutcome(int Code, IReadOnlyList<ItemGrant> Recycle)
{
    public RewardDelivery Delivery { get; init; } = RewardDelivery.Empty;
    public bool Ok => Code == 0;
    public static MotiveDecomposeOutcome Rejected(int code) => new(code, []);
}
