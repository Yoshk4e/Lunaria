using Lunaria.Game.Player.Rewards;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private RewardMutation DeliverRewards(RewardResolution resolution, EnmItemReason reason, DateTimeOffset now)
    {
        ExpireInventory(now);
        var credited = new List<ItemGrant>();
        var stored = new List<ItemGrant>();
        var undelivered = new List<ItemGrant>(resolution.Unresolved);
        var collectedCreatures = new List<SilverCreatureInfo>();
        var newcomers = new List<CharacterData>();
        var newMotives = new List<CmdMotiveData>();
        var enrolled = new List<ItemGrant>();
        var acquired = new Dictionary<uint, uint>();
        var motivesAcquired = new Dictionary<uint, uint>();

        void Acquired(uint id, uint count)
        {
            acquired[id] = (uint)Math.Min((ulong)acquired.GetValueOrDefault(id) + count, uint.MaxValue);
        }

        var changedPasses = new List<uint>();
        uint teamExpFromItems = 0;
        int? stamina = null;
        var claimTime = checked((ulong)now.ToUnixTimeMilliseconds());

        foreach (var resolved in resolution.Items)
        {
            var grant = resolved;

            if (grant.Count == 0)
                continue;

            if (ConvertExpiredGrant(grant, now))
                continue;

            var useType = assets.Items.Get(grant.ItemId) is { AutoUse: true } row ? (ItemUseType)row.UseType : ItemUseType.None;

            switch (useType)
            {
                case ItemUseType.ConvertFurniture:
                    if (ConvertFurniture(grant.ItemId, grant.Count) != 0) undelivered.Add(grant);
                    else Acquired(grant.ItemId, grant.Count);
                    continue;
                case ItemUseType.UnlockComposeRecipe:
                    var recipeCode = CheckRecipeToken(grant.ItemId);

                    if (recipeCode == 0)
                    {
                        UnlockRecipeToken(grant.ItemId);
                        Acquired(grant.ItemId, 1);
                        if (grant.Count == 1) continue;

                        grant = grant with { Count = grant.Count - 1 };
                        break;
                    }
                    if (recipeCode == (int)EnmTextCode.EnmTextComposeRecipeAlreadyUnlocked) break;

                    undelivered.Add(grant);
                    continue;

                case ItemUseType.AddHouseFragment when assets.Items.Get(grant.ItemId)!.Param is [var fragmentId]
                                                        && assets.HouseDispatch.Fragment(fragmentId) is not null:
                    var fragmentReward = AddHouseFragment(fragmentId, grant.Count);
                    if (fragmentReward.Count > 0)
                    {
                        Acquired(grant.ItemId, fragmentReward.Count);
                        NotifyHouseSystem();
                    }
                    continue;

                case ItemUseType.AddLockPickingExp when assets.Items.Get(grant.ItemId)!.Param is [var lockExperience]:
                    var lockExperienceTotal = (ulong)lockExperience * grant.Count;

                    if (lockExperienceTotal > uint.MaxValue) undelivered.Add(grant);
                    else
                    {
                        GrantLockPickingExperience((uint)lockExperienceTotal);
                        Acquired(grant.ItemId, grant.Count);
                    }
                    continue;

                case ItemUseType.AddCoin when assets.Items.MoneyTypeOf(grant.ItemId) is { } moneyType:
                    if (Wallet.Credit(moneyType, grant.Count) != 0)
                        undelivered.Add(grant);
                    else
                    {
                        credited.Add(grant);

                        if (moneyType == (int)MoneyType.IntelCoin)
                        {
                            Houses.AddIntelExperience(grant.Count);
                            _changes.Add(new SCIntelCoinEarnedNtf { TotalIntelCoinEarned = Houses.System.IntelExperience });
                        }
                        Acquired(grant.ItemId, grant.Count);
                    }
                    continue;

                case ItemUseType.AddTeamExp when assets.Items.TeamExpOf(grant.ItemId) is { } perItem:
                    var experience = (ulong)perItem * grant.Count + teamExpFromItems;

                    if (experience > uint.MaxValue)
                        undelivered.Add(grant);
                    else
                    {
                        teamExpFromItems = (uint)experience;
                        Acquired(grant.ItemId, grant.Count);
                    }
                    continue;

                case ItemUseType.AddWantedTalentPoints when assets.Items.Get(grant.ItemId)!.Param.Count == 1:
                    GrantWantedTalentPoints(assets.Items.Get(grant.ItemId)!.Param[0], grant.Count);
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                case ItemUseType.AddWantedWeeklyCredit:
                    GrantWantedCredit(grant.Count);
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                case ItemUseType.AddBpExp when assets.BattlePasses.PassForItem(grant.ItemId) is { } passId:
                    // Preserve out-of-window XP items instead of acknowledging XP that was never applied.
                    if (BattlePasses.CheckOpen(passId) != 0) break;

                    var beforeExperience = BattlePasses.TotalExperience(passId);

                    if (BattlePasses.AddExp(passId, grant.Count).Changed && !changedPasses.Contains(passId))
                        changedPasses.Add(passId);
                    if (InWantedRun) Wanted.RecordPassExperience(passId, BattlePasses.TotalExperience(passId) - beforeExperience);
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                // The client announces that duplicates become the trait item of the character until its traits are filled.
                case ItemUseType.AddCharacter when assets.Items.Get(grant.ItemId)!.Param.Count > 0:
                    {
                        var characterId = assets.Items.Get(grant.ItemId)!.Param[0];
                        var character = Characters.Add(Guid, characterId);

                        if (character.Ok)
                        {
                            newcomers.Add(Characters.ToCharacterData(Characters.Get(character.InstId)!));
                            enrolled.Add(new ItemGrant(grant.ItemId, 1));
                            Acquired(grant.ItemId, count: 1);

                            if (grant.Count == 1)
                                continue;

                            grant = grant with { Count = grant.Count - 1 };
                        }

                        if (Characters.InstanceOf(characterId) is { } owned && assets.Constellations.CostItem(characterId) is not 0 and var traitItem)
                        {
                            var bonuses = assets.Gacha.Bonuses;
                            var held = Bag.CountOf(traitItem) + (ulong)Skills.ConstellationLevel(owned.InstId);
                            var traits = held >= bonuses.DuplicateTraitLimit ? 0u : Math.Min(grant.Count, bonuses.DuplicateTraitLimit - (uint)held);

                            if (grant.Count > traits)
                            {
                                var perCopy = (ulong)bonuses.ExcessShards((Rarity)assets.Items.Get(grant.ItemId)!.Rare);
                                var shards = new ItemGrant(bonuses.MindShardItem, (uint)Math.Min(uint.MaxValue, perCopy * (grant.Count - traits)));

                                if (Wallet.Credit(assets.Items.MoneyTypeOf(shards.ItemId)!.Value, shards.Count) != 0) undelivered.Add(shards);
                                else
                                {
                                    credited.Add(shards);
                                    Acquired(shards.ItemId, shards.Count);
                                }
                            }
                            if (traits == 0) continue;

                            grant = new ItemGrant(traitItem, traits);
                        }
                        break;
                    }

                case ItemUseType.AddEquipment when assets.Items.Get(grant.ItemId)!.Param.Count > 0:
                    {
                        uint added = 0;
                        var tid = assets.Items.Get(grant.ItemId)!.Param[0];
                        while (added < grant.Count && Equipment.Add(Guid, tid)) added++;

                        if (added > 0)
                        {
                            enrolled.Add(new ItemGrant(grant.ItemId, added));
                            Acquired(grant.ItemId, added);
                        }
                        if (added == grant.Count) continue;

                        undelivered.Add(grant with { Count = grant.Count - added });
                        continue;
                    }

                case ItemUseType.AddMotive when assets.Items.Get(grant.ItemId)!.Param.Count > 0:
                    {
                        uint added = 0;
                        var motiveId = assets.Items.Get(grant.ItemId)!.Param[0];

                        while (added < grant.Count)
                        {
                            var addition = Motives.Add(Guid, motiveId, claimTime);
                            if (!addition.Ok) break;

                            newMotives.Add(Motives.ToCmdMotiveData(Motives.Get(addition.UniqId)!));
                            added++;
                        }

                        if (added > 0)
                        {
                            enrolled.Add(new ItemGrant(grant.ItemId, added));
                            Acquired(grant.ItemId, added);
                            motivesAcquired[motiveId] = (uint)Math.Min(uint.MaxValue, (ulong)motivesAcquired.GetValueOrDefault(motiveId) + added);
                        }

                        if (added == grant.Count)
                            continue;

                        undelivered.Add(grant with { Count = grant.Count - added });
                        continue;
                    }

                case ItemUseType.AddStamina when assets.Items.StaminaOf(grant.ItemId) is { } perPoint:
                    var staminaAmount = perPoint * grant.Count;

                    if (staminaAmount <= int.MaxValue && Progress.AddStamina((int)staminaAmount, now) == 0)
                    {
                        stamina = Progress.Stamina;
                        Acquired(grant.ItemId, grant.Count);
                    } else
                        undelivered.Add(grant);
                    continue;

                case ItemUseType.AddRiskValue when assets.Items.Get(grant.ItemId)!.Param.Count == 1:
                    IntelRiskData();
                    var riskAmount = (ulong)assets.Items.Get(grant.ItemId)!.Param[0] * grant.Count;

                    if (IntelRisk.CheckAdd(riskAmount) == 0)
                    {
                        IntelRisk.Add(checked((uint)riskAmount));
                        Acquired(grant.ItemId, grant.Count);
                        _changes.Add(IntelRiskNotification());
                    } else undelivered.Add(grant);
                    continue;

                case ItemUseType.AddSilverCreatureInstituteExp when assets.SilverCreatures.InstituteExpOf(grant.ItemId) is { } instituteExp:
                    if (SilverCreatures.AddInstituteExp((ulong)instituteExp * grant.Count)) NotifySilverCreatureInstitute();
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                case ItemUseType.AddHouseSystemExp when assets.Items.Get(grant.ItemId)!.Param.Count == 1:
                    Houses.AddExperience((ulong)assets.Items.Get(grant.ItemId)!.Param[0] * grant.Count);
                    NotifyHouseSystem();
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                case ItemUseType.AddHeadIcon or ItemUseType.AddHeadFrame or ItemUseType.AddTitle or ItemUseType.AddProfileDecoration:
                    UnlockProfileItem(useType, grant.ItemId);
                    Acquired(grant.ItemId, grant.Count);
                    continue;

                case ItemUseType.AddVehicleSkin:
                    var skinCode = CheckVehicleSkinItem(grant.ItemId);

                    if (skinCode == 0)
                    {
                        UnlockVehicleSkinItem(grant.ItemId, reason);
                        Acquired(grant.ItemId, 1);
                        if (grant.Count == 1) continue;

                        grant = grant with { Count = grant.Count - 1 };
                    } else if (skinCode != (int)EnmTextCode.EnmTextVehicleSkinAlreadyOwned)
                    {
                        undelivered.Add(grant);
                        continue;
                    }
                    // Duplicate skin tokens remain inventory items; no conversion reward is defined natively.
                    break;

                case ItemUseType.AddCharacterSkin:
                    var characterSkinCode = CheckCharacterSkinItem(grant.ItemId);
                    if (characterSkinCode == 0)
                    {
                        UnlockCharacterSkin(assets.CharacterSkins.ForToken(grant.ItemId)!, reason);
                        Acquired(grant.ItemId, 1);
                        if (grant.Count == 1) continue;

                        grant = grant with { Count = grant.Count - 1 };
                    } else if (characterSkinCode != (int)EnmTextCode.EnmTextCharacterSkinAlreadyUnlocked)
                    {
                        undelivered.Add(grant);
                        continue;
                    }
                    break;

                case ItemUseType.AddSilverCreature:
                    {
                        uint added = 0;

                        while (added < grant.Count)
                        {
                            var creature = SilverCreatures.TryCollect(grant.ItemId, Guid, Progress.WorldLevel);

                            if (creature is null)
                                break;

                            collectedCreatures.Add(creature);
                            added++;
                        }

                        if (added > 0) Acquired(grant.ItemId, added);

                        if (added == grant.Count)
                            continue;

                        grant = grant with { Count = grant.Count - added };

                        break;
                    }
            }

            var result = Bag.Add(grant.ItemId, grant.Count);

            if (result.AnyStored)
            {
                stored.Add(new ItemGrant(grant.ItemId, result.Stored));
                Acquired(grant.ItemId, result.Stored);
            }
            var missed = grant.Count - result.Stored - result.Discarded;

            if (missed > 0)
                undelivered.Add(new ItemGrant(grant.ItemId, missed));
        }

        var delivery = new RewardDelivery {
            Reason = reason,
            Credited = credited.ToArray(), Stored = stored.ToArray(), Undelivered = undelivered.ToArray(),
            DirectFailures = undelivered.ToArray(),
            CollectedCreatures = collectedCreatures,
            TeamExpFromItems = teamExpFromItems, Newcomers = newcomers, NewMotives = newMotives, Enrolled = enrolled,
            TeamExpFromReason = TeamExpFor(reason),
            ChangedBattlePasses = changedPasses, Stamina = stamina
        };
        ApplyTeamExperience(delivery.TeamExpAwarded);
        return new RewardMutation(delivery, acquired, motivesAcquired);
    }
}
