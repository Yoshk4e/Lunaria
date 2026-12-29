using Lunaria.Game.Characters;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public ItemUseOutcome UseItem(uint itemId, uint count, IReadOnlyList<ulong> parameters, uint expireTime = 0)
    {
        using var operationTime = BeginOperation();
        ExpireInventory(UtcNow);
        var previousStamina = Progress.Stamina;
        var result = UseItemCore(itemId, count, parameters, expireTime);

        // Natural regeneration can still apply when item use fails.
        if (Progress.Stamina != previousStamina)
            Gameplay.Publish(new StaminaChanged(Progress.Stamina));

        if (result.Code == 0 && result.Used > 0)
        {
            Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeUse));

            if (result.ChangedCdType != 0 && result.ChangedCdReadyUnix != 0)
                Gameplay.Publish(new CooldownStarted(result.ChangedCdType, result.ChangedCdReadyUnix));

            if (result.ChangedCharacters.Count > 0)
                Gameplay.Publish(new VitalsChanged(result.ChangedCharacters));

            if (result.ChangedTemporaryLiquid)
                Gameplay.Publish(new LiquidChanged());

            if (result.ChangedSatiety is { } satiety)
                Gameplay.Publish(new SatietyChanged(satiety));

            if (result.ChangedBattlePass != 0)
                Gameplay.Publish(new BattlePassChanged(result.ChangedBattlePass));

            if (result.BuffChanges is { Count: > 0 } || result.BuffRemoved is { Count: > 0 })
                Gameplay.Publish(new BuffsChanged(result.BuffChanges ?? [], result.BuffRemoved ?? []));

            // Capture the spend before ItemUsed can trigger task rewards and change its snapshot.
            Gameplay.Publish(new ItemUsed(itemId, result.Used));
        }

        return new ItemUseOutcome(result.Code, result.Used, result.Remaining);
    }

    private ItemUseEffects UseItemCore(uint itemId, uint count, IReadOnlyList<ulong> parameters, uint expireTime)
    {
        var held = Bag.CountOf(itemId, expireTime);
        var reject = new ItemUseEffects(Code: 0, Used: 0, held, [], ChangedTemporaryLiquid: false);

        if (count == 0)
            return reject with { Code = (int)EnmTextCode.EnmTextItemUseZero };

        if (assets.Items.Get(itemId) is not { } item)
            return reject with { Code = (int)EnmTextCode.EnmTextWrongParam };

        if ((ItemUseType)item.UseType == ItemUseType.ConvertMonthCard)
        {
            if (count != 1) return reject with { Code = (int)EnmTextCode.EnmTextItemUseTooMuch };
            if (parameters.Count != 0 || item.Param is not [var cardId])
                return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (held == 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var purchase = MonthCards.Buy(cardId, UtcNow);
            if (purchase.Result != 0) return reject with { Code = purchase.Result };

            // The checked stack and card are updated in the same role operation.
            if (Bag.Remove(itemId, 1, expireTime) != 0)
                throw new InvalidOperationException("The checked monthly card voucher could not be consumed.");

            foreach (var notification in DeliverMonthCardPurchase(cardId, purchase).Presentation)
                _changes.Add(notification);

            return new ItemUseEffects(Code: 0, Used: 1, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.ConvertBattlePass)
        {
            if (count != 1) return reject with { Code = (int)EnmTextCode.EnmTextItemUseTooMuch };
            if (parameters.Count != 0) return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (held == 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var code = RedeemBigMonthCardVoucher(itemId, expireTime);
            return code == 0 ?
                new ItemUseEffects(Code: 0, Used: 1, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false) :
                reject with { Code = code };
        }

        if ((ItemUseType)item.UseType == ItemUseType.ConvertFurniture)
        {
            if (held < count) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            if (assets.Furniture.Token(itemId) is not { } furniture || item.UseLimit != 0 && count > item.UseLimit)
                return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };

            var code = Furniture.CheckAcquire(furniture, count, Houses.IsOwned);
            if (code != 0) return reject with { Code = code };
            if (Bag.Remove(itemId, count, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            ConvertFurniture(itemId, count);
            return new ItemUseEffects(Code: 0, Used: count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.SelectAward)
        {
            if (item.UseLimit != 0 && count > item.UseLimit) return reject with { Code = (int)EnmTextCode.EnmTextItemUseTooMuch };
            if (SelectedAwards(item, count, parameters) is not { } awards) return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (held < count || Bag.Remove(itemId, count, expireTime) != 0)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var delivery = GrantRewards(awards, EnmItemReason.EnmItemChangeUse);
            foreach (var notification in delivery.Presentation) _changes.Add(notification);
            return new ItemUseEffects(Code: 0, Used: count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.AddLockPickingExp)
        {
            if (held < count) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            if (item.Param is not [var experience] || item.UseLimit != 0 && count > item.UseLimit
                                                   || (ulong)experience * count > uint.MaxValue)
                return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (Bag.Remove(itemId, count, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            GrantLockPickingExperience(experience * count);
            return new ItemUseEffects(Code: 0, Used: count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.UnlockComposeRecipe)
        {
            if (count != 1 || parameters.Count != 0) return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (held < 1) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var code = CheckRecipeToken(itemId);
            if (code != 0) return reject with { Code = code };
            if (Bag.Remove(itemId, 1, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            UnlockRecipeToken(itemId);
            return new ItemUseEffects(Code: 0, Used: 1, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.AddVehicleSkin)
        {
            if (held < 1) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var code = CheckVehicleSkinItem(itemId);
            if (code != 0) return reject with { Code = code };
            if (Bag.Remove(itemId, 1, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            UnlockVehicleSkinItem(itemId, EnmItemReason.EnmItemChangeNormal);
            return new ItemUseEffects(Code: 0, Used: 1, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.AddCharacterSkin)
        {
            if (count != 1 || parameters.Count != 0) return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };
            if (held == 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var code = CheckCharacterSkinItem(itemId);
            if (code != 0) return reject with { Code = code };
            if (Bag.Remove(itemId, 1, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            UnlockCharacterSkin(assets.CharacterSkins.ForToken(itemId)!, EnmItemReason.EnmItemChangeUse);
            return new ItemUseEffects(Code: 0, Used: 1, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if ((ItemUseType)item.UseType == ItemUseType.AddRiskValue)
        {
            if (held < count) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            if (item.Param.Count != 1 || item.UseLimit != 0 && count > item.UseLimit)
                return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };

            IntelRiskData();
            var amount = (ulong)item.Param[0] * count;
            var code = IntelRisk.CheckAdd(amount);
            if (code != 0) return reject with { Code = code };
            if (Bag.Remove(itemId, count, expireTime) != 0) return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            IntelRisk.Add(checked((uint)amount));
            _changes.Add(IntelRiskNotification());
            return new ItemUseEffects(Code: 0, Used: count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        if (assets.SilverCreatures.InstituteExpOf(itemId) is { } instituteExp)
        {
            if (held < count || Bag.Remove(itemId, count, expireTime) != 0)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            if (SilverCreatures.AddInstituteExp((ulong)instituteExp * count)) NotifySilverCreatureInstitute();
            return new ItemUseEffects(Code: 0, count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false);
        }

        // Battle-pass XP items have no effect row. Each gives one XP, and UseLimit 0 means unlimited.
        if (assets.BattlePasses.PassForItem(itemId) is { } passId)
        {
            if (parameters.Count != 0 || item.UseLimit != 0 && count > item.UseLimit)
                return reject with { Code = (int)EnmTextCode.EnmTextInvalidArgs };

            var passCode = BattlePasses.CheckOpen(passId);
            if (passCode != 0) return reject with { Code = passCode };

            if (held < count)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            if (Bag.Remove(itemId, count, expireTime) != 0)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            var (changed, _) = BattlePasses.AddExp(passId, count);
            return new ItemUseEffects(Code: 0, count, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false, changed ? passId : 0);
        }

        // Stamina items have no effect row and can exceed the natural regeneration cap.
        if (assets.Items.StaminaOf(itemId) is { } staminaPerUse)
        {
            if (staminaPerUse <= 0)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNoUsehandler };

            var staminaNow = UtcNow;
            Progress.Regenerate(staminaNow);
            var missing = Progress.StaminaMax - Progress.Stamina;

            if (missing <= 0)
                return reject with { Code = (int)EnmTextCode.EnmTextStaminaRecoverMax };

            var staminaUses = Math.Min(count, (uint)Math.Ceiling((double)missing / staminaPerUse));

            if (Bag.Remove(itemId, staminaUses, expireTime) != 0)
                return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

            Progress.AddStamina((int)Math.Min((long)staminaPerUse * staminaUses, int.MaxValue), staminaNow);

            return new ItemUseEffects(Code: 0, staminaUses, Bag.CountOf(itemId), [], ChangedTemporaryLiquid: false,
                ChangedBattlePass: 0, BuffChanges: null, BuffRemoved: null, ChangedCdType: 0, ChangedCdReadyUnix: 0, ChangedSatiety: null,
                Progress.Stamina);
        }

        if (item.UseLimit > 0 && count > item.UseLimit)
            return reject with { Code = (int)EnmTextCode.EnmTextItemUseTooMuch };

        if (held < count)
            return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

        if (assets.ItemEffects.Effect(itemId) is not { } effect)
            return reject with { Code = (int)EnmTextCode.EnmTextItemNoUsehandler };

        var now = UtcNow;
        uint cdType = 0;
        uint cdSeconds = 0;
        uint cdReadyUnix = 0;

        if (assets.ItemEffects.Cooldown(itemId) is { } cooldown)
        {
            if (Cooldowns.ReadyAt(cooldown.TypeId) > now)
                return reject with { Code = (int)EnmTextCode.EnmTextItemCd };

            cdType = cooldown.TypeId;
            cdSeconds = cooldown.Seconds;
        }

        if (!TryResolveItemTargets(effect, parameters, out var targets))
            return reject with { Code = (int)EnmTextCode.EnmTextWrongParam };

        var hasImmediate = TryResolveItemPlan(effect, targets, out var plan);
        var hasTimedBuffs = effect.TimedBuffs.Count > 0;

        if (!hasImmediate && !hasTimedBuffs)
            return reject with { Code = (int)EnmTextCode.EnmTextItemNoUsehandler };

        if (hasImmediate && plan.Kind == ItemEffectKind.Blood && !effect.Revive)
            targets = targets.Where(id => TeamCharacterHp(id) > 0).ToArray();

        var usable = hasImmediate ?
            Math.Min(count, plan.Kind switch {
                ItemEffectKind.Blood => UsesUntilHpFull(targets, plan),
                ItemEffectKind.PermanentLiquid => UsesUntilPermanentLiquidFull(targets[0], plan),
                _ => UsesUntilTemporaryLiquidFull(plan)
            }) :
            0;

        // A timed buff consumes one item even when its healing has nothing to restore.
        // Its immediate effects still apply to eligible targets from that same use.
        if (hasTimedBuffs) usable = 1;

        if (usable == 0)
            return reject;

        if (Bag.Remove(itemId, usable, expireTime) != 0)
            return reject with { Code = (int)EnmTextCode.EnmTextItemNotEnough };

        cdReadyUnix = Cooldowns.Start(cdType, cdSeconds, now);

        var changedCharacters = new List<ulong>();
        var changedLiquid = false;

        if (hasImmediate && plan.Kind == ItemEffectKind.Blood)
        {
            foreach (var instId in targets)
            {
                var perUse = HpPerUse(instId, TeamCharacterMaxHp(instId), plan);
                var before = TeamCharacterHp(instId);
                SetTeamCharacterVitals(instId, hp: (int)Math.Min(int.MaxValue, before + usable * perUse));

                if (TeamCharacterHp(instId) != before)
                    changedCharacters.Add(instId);
            }
        } else if (hasImmediate && plan.Kind == ItemEffectKind.PermanentLiquid)
        {
            var before = TeamCharacterLiquid(targets[0]);
            var perUse = LiquidPerUse(targets[0], plan);
            SetTeamCharacterVitals(targets[0], liquid: (int)Math.Min(int.MaxValue, before + (long)usable * perUse));

            if (TeamCharacterLiquid(targets[0]) != before)
                changedCharacters.Add(targets[0]);
        } else if (hasImmediate)
        {
            changedLiquid = AddCurrentTeamLiquid(plan.Element, checked((int)usable * plan.Value));
        }

        var buffChanges = new List<(PBBuffData Data, bool Refreshed)>();
        var buffRemoved = new List<uint>();

        foreach (var buffId in effect.TimedBuffs)
        {
            var (code, refreshed, updated, displaced) = Buffs.Apply(buffId, now);
            if (code != 0) continue;

            if (updated is not null) buffChanges.Add((updated, refreshed));
            buffRemoved.AddRange(displaced);
        }

        var satiety = ApplySatiety(effect.Satiety, usable);

        return new ItemUseEffects(Code: 0, usable, Bag.CountOf(itemId), changedCharacters, changedLiquid,
            ChangedBattlePass: 0, buffChanges, buffRemoved, cdType, cdReadyUnix, satiety);
    }

    private bool TryResolveItemTargets(
        ItemUseEffect effect,
        IReadOnlyList<ulong> parameters,
        out IReadOnlyList<ulong> targets
    )
    {
        if (effect.Effects.Count == 0)
        {
            targets = [];
            return false;
        }

        var targetType = effect.Effects[0].TargetType;

        targets = targetType switch {
            1 or 2 => CurrentTeamMembers(),
            3 => parameters.Count == 1 && (Characters.Owns(parameters[0]) || Trial(parameters[0]) is not null) ? [parameters[0]] : [],
            4 => parameters.Count == 1 && Characters.InstanceOf((uint)parameters[0]) is { } character ? [character.InstId] : [],
            _ => []
        };

        return targets.Count > 0;
    }

    private bool TryResolveItemPlan(
        ItemUseEffect effect,
        IReadOnlyList<ulong> targets,
        out ItemEffectPlan plan
    )
    {
        plan = default;

        if (targets.Count == 0 || effect.Effects.Count == 0)
            return false;

        foreach (var immediate in effect.Effects)
        {
            if (effect.Kind is ItemEffectKind.Blood or ItemEffectKind.PermanentLiquid)
            {
                var blood = effect.Kind == ItemEffectKind.Blood;

                var firstMatches = blood ?
                    immediate.FirstAttributeId is not 0
                    && (immediate.FirstAttributeId == assets.Inside.Attr.Hp
                        || immediate.FirstAttributeId == assets.Inside.Attr.Maxhp) :
                    immediate.FirstAttributeId is not 0
                    && (immediate.FirstAttributeId == assets.Inside.Attr.PermanentLiquid
                        || immediate.FirstAttributeId == assets.Inside.Attr.PermanentLiquidMax);

                var secondMatches = blood ?
                    immediate.SecondAttributeId is not 0
                    && (immediate.SecondAttributeId == assets.Inside.Attr.Hp
                        || immediate.SecondAttributeId == assets.Inside.Attr.Maxhp) :
                    immediate.SecondAttributeId is not 0
                    && (immediate.SecondAttributeId == assets.Inside.Attr.PermanentLiquid
                        || immediate.SecondAttributeId == assets.Inside.Attr.PermanentLiquidMax);

                if (firstMatches || secondMatches)
                {
                    plan = new ItemEffectPlan(
                        effect.Kind,
                        firstMatches ? immediate.FirstValue : immediate.SecondValue,
                        firstMatches ? immediate.FirstRatio : immediate.SecondRatio,
                        Element: 0);
                    return plan.Value > 0 || plan.Ratio > 0;
                }
            } else if (effect.Kind == ItemEffectKind.LiquidSilver
                       && immediate.TemporaryLiquidElement is >= 1 and <= 7
                       && immediate.TemporaryLiquidAmount > 0)
            {
                plan = new ItemEffectPlan(
                    effect.Kind,
                    immediate.TemporaryLiquidAmount,
                    Ratio: 0,
                    immediate.TemporaryLiquidElement);
                return true;
            }
        }

        return false;
    }

    private int HpPerUse(ulong instId, int maxHp, ItemEffectPlan plan) =>
        (int)Math.Clamp(plan.Value + (long)maxHp * plan.Ratio / 10_000, min: 0, int.MaxValue);

    private int? ApplySatiety(int perUse, uint consumed)
    {
        if (perUse <= 0 || consumed == 0)
            return null;

        var before = Progress.Satiety;
        Progress.SetSatiety(before + perUse * (int)consumed);
        return Progress.Satiety == before ? null : Progress.Satiety;
    }

    private uint UsesUntilHpFull(IReadOnlyList<ulong> targets, ItemEffectPlan plan)
    {
        uint usable = 0;

        foreach (var instId in targets)
        {
            var maxHp = TeamCharacterMaxHp(instId);
            var perUse = HpPerUse(instId, maxHp, plan);

            if (perUse <= 0)
                return 0;

            var missing = maxHp - TeamCharacterHp(instId);

            if (missing > 0)
                usable = Math.Max(usable, (uint)Math.Ceiling((double)missing / perUse));
        }

        return usable;
    }

    private int LiquidPerUse(ulong instId, ItemEffectPlan plan) =>
        (int)Math.Clamp(plan.Value + (long)TeamCharacterMaxLiquid(instId) * plan.Ratio / 10_000, min: 0, int.MaxValue);

    private uint UsesUntilPermanentLiquidFull(ulong instId, ItemEffectPlan plan) =>
        LiquidPerUse(instId, plan) <= 0 ?
            0 :
            (uint)Math.Ceiling(
                (double)Math.Max(val1: 0, TeamCharacterMaxLiquid(instId) - TeamCharacterLiquid(instId))
                / LiquidPerUse(instId, plan));

    private uint UsesUntilTemporaryLiquidFull(ItemEffectPlan plan)
    {
        if (plan.Value <= 0)
            return 0;

        var members = ActiveTemporaryTeam?.Members ?? Teams.CurrentTeam()?.Members ?? [];

        var current = members.Where(member => assets.Characters.ElementOf(member.CharacterId) == plan.Element)
            .Select(member => (int)member.TemporaryLiquid).DefaultIfEmpty(TeamLiquid.MaxBasisPoints).Min();
        var missing = TeamLiquid.MaxBasisPoints - current;
        return missing <= 0 ? 0 : (uint)Math.Ceiling((double)missing / plan.Value);
    }

    public readonly record struct ItemUseOutcome(int Code, uint Used, uint Remaining);

    /// <summary>The client sends the chosen item IDs. Each choice must be a different entry of the item.</summary>
    private ItemGrant[]? SelectedAwards(PItemTable item, uint count, IReadOnlyList<ulong> choices)
    {
        if (item.SelectAward is not { } crate || choices.Count != crate.SelectionCount
            || choices.Distinct().Count() != choices.Count) return null;

        var awards = new ItemGrant[choices.Count];
        for (var index = 0; index < choices.Count; index++)
        {
            var choice = choices[index];
            var option = crate.Options.FirstOrDefault(option => option.ItemId == choice);
            var total = (ulong)option.Count * count;
            if (total is 0 or > uint.MaxValue || !assets.Items.Exists(option.ItemId)) return null;

            awards[index] = option with { Count = (uint)total };
        }

        return awards;
    }

    private readonly record struct ItemUseEffects(
        int Code,
        uint Used,
        uint Remaining,
        IReadOnlyList<ulong> ChangedCharacters,
        bool ChangedTemporaryLiquid,
        uint ChangedBattlePass = 0,
        IReadOnlyList<(PBBuffData Data, bool Refreshed)>? BuffChanges = null,
        IReadOnlyList<uint>? BuffRemoved = null,
        uint ChangedCdType = 0,
        uint ChangedCdReadyUnix = 0,
        int? ChangedSatiety = null,
        int? ChangedStamina = null
    );

    private readonly record struct ItemEffectPlan(ItemEffectKind Kind, int Value, int Ratio, int Element);
}
