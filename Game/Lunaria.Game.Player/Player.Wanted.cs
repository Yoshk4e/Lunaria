using Lunaria.Game.Logging;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed record WantedAdventureOutcome(int Result, bool Completed, SCWantedStepNtf? Step, RewardDelivery Delivery, int OptionResult);

public sealed partial class Player
{
    public int EnterWanted(uint entryId, IReadOnlyList<uint>? characterIds = null)
    {
        using var operationTime = BeginOperation();

        if (Dungeons.Current is not null || InAbyss || Battles.Current is not null)
        {
            Log.Flag("wanted {EntryId} entry refused, a dungeon or battle is active", entryId);
            return (int)EnmTextCode.EnmTextWrongParam;
        }
        InstallQuestGates();
        // Continue on the Case Simulation screen sends the same request for the run left in progress
        // (SCWantedOutsideData current_id): resume it instead of starting over.
        var resume = Wanted.CaptureRun()?.EntryId == entryId;
        var resourcesBefore = Wanted.ToResource();
        var code = resume ? 0 : Wanted.CheckEnter(entryId);

        if (code != 0)
            return code;

        // The entry request carries the main team (s_CSM_WPE_WantedPosterEnter.RequestEnterWP sends
        // TeamData:GetCurrentTeam().characters), while the lineup picked on the wanted screen arrives earlier through the
        // temporary team update. Use the request only when no lineup was picked for this entry.
        var picked = _temporarySelections.ContainsKey((EnmTmpTeamType.Wanted, (ulong)entryId, 0UL));

        if (characterIds is { Count: > 0 } && !picked)
        {
            if (characterIds.Count > Lunaria.Game.Characters.TeamManager.MaxMembers)
                return (int)EnmTextCode.EnmTextWrongParam;

            var previous = QueryTemporaryTeam((int)EnmTmpTeamType.Wanted, entryId);
            var selection = new TeamData { TeamId = entryId };

            for (var index = 0; index < characterIds.Count; index++)
            {
                if (characterIds[index] == 0) continue;

                if (Characters.Get(characterIds[index]) is not {} character) return (int)EnmTextCode.EnmTextWrongParam;

                var member = previous?.MemberData.FirstOrDefault(m => m.InstId == character.InstId)?.Clone()
                             ?? new TeamMemberData { InstId = character.InstId, CharacterId = character.CharacterId };
                member.MemberSlotId = (uint)index + 1;
                selection.MemberData.Add(member);
            }
            var selectionResult = UpdateTemporaryTeam((int)EnmTmpTeamType.Wanted, entryId, selection);
            if (selectionResult.Result != 0) return selectionResult.Result;
        }

        if (QueryTemporaryTeam((int)EnmTmpTeamType.Wanted, entryId)?.MemberData.Count is not > 0)
            return (int)EnmTextCode.EnmTextWrongParam;

        if (resume)
            Log.Flag("wanted run on entry {EntryId} resumed at step {Step}", entryId, Wanted.CurrentStep);
        else
        {
            var selection = Selection(EnmTmpTeamType.Wanted, entryId, 0)!;
            Wanted.Enter(entryId, selection.Members.OrderBy(member => member.Slot).Select(member => member.CharacterId).ToArray());

            _temporarySelections[(EnmTmpTeamType.Wanted, entryId, 0)] = selection with {
                Members = selection.Members.Select(member => member with { Gems = [] }).ToArray()
            };
            Tasks.ResetNamespace(TaskAssets.Wanted, assets.Hunts.QuestIds);
        }
        Wanted.Suspend(false);
        // Publish before the team of the run is active, or its first catalysts announce that team ahead of the travel.
        if (!resume) Gameplay.Publish(new WantedResourcesChanged(resourcesBefore));
        ReconcileTemporaryTeam(notify: false);
        if (!resume) EquipWantedGems(notify: false);
        NotifyWantedCurrency(Wanted.CurrencyId);
        return 0;
    }

    public EnterMapResult EnterMap(ulong mapId, ulong teleportId) =>
        Map.BeginEnter(mapId, teleportId, Wanted.Arrival(mapId == 0 ? Map.SpawnMap : mapId));

    /// <summary>
    /// CS_WANTED_LEAVE is "End for now": the client goes back to the open world and Case Simulation then offers
    /// Continue or End (CS_WANTED_OVER) for the run. Keep the run and suspend it; it only closes on settlement.
    /// </summary>
    public int LeaveWanted()
    {
        using var operationTime = BeginOperation();
        if (Battles.Current is not null) return (int)EnmTextCode.EnmTextWrongParam;

        if (Wanted.IsRunning)
        {
            Log.Event("wanted run on entry {EntryId} left at step {Step}, kept for Continue", Wanted.CurrentEntryId, Wanted.CurrentStep);
            Wanted.Suspend(true);
            ReconcileTemporaryTeam(notify: false);
            return 0;
        }
        var code = Wanted.Leave();
        Log.Event("wanted leave returned {Result}", code);

        if (code == 0)
        {
            Tasks.ResetNamespace(TaskAssets.Wanted, assets.Hunts.QuestIds);
            ReconcileTemporaryTeam(notify: false);
        }
        return code;
    }

    public (int Result, bool Finished, SCWantedStepNtf? Notification) ChooseWantedAward(
        uint wantedId,
        uint stepAwardId,
        ulong stepAwardUid,
        uint award,
        ulong replacedBionicsId
    )
    {
        using var operationTime = BeginOperation();
        var before = Wanted.ToResource();
        var beforeNpcs = Wanted.Npcs();
        var type = Wanted.CaptureRun()?.Current.Awards.FirstOrDefault(a => a.AwardId == stepAwardId)?.Type;
        var result = Wanted.ChooseAward(wantedId, stepAwardId, stepAwardUid, award, replacedBionicsId);

        if (result.Result == 0)
        {
            RecycleRemovedWantedCreatures(before);
            Gameplay.Publish(new WantedResourcesChanged(before, (EWantedAwardType?)type));
            NotifyWantedNpcs(beforeNpcs);
        }
        return result;
    }

    public int GiveUpWantedBionics(ulong id)
    {
        using var operationTime = BeginOperation();
        var before = Wanted.ToResource();
        var code = Wanted.GiveUpBionics(id);

        if (code == 0)
        {
            RecycleRemovedWantedCreatures(before);
            Gameplay.Publish(new WantedResourcesChanged(before));
        }
        return code;
    }

    private void RecycleRemovedWantedCreatures(CmdWantedResource before)
    {
        var owned = Wanted.ToResource().Bionics.Select(b => (b.UniqId, b.BionicsId)).ToHashSet();

        var price = before.Bionics.Where(b => !owned.Contains((b.UniqId, b.BionicsId)))
            .Sum(b => (long)(assets.Wanted.Creature(b.BionicsId)?.Price ?? 0));
        if (price > 0) Wanted.CreditCoins(checked((uint)price));
    }

    public WantedAdventureOutcome ResolveWantedAdventure(
        uint adventureId,
        uint contentId,
        uint dialogId
    )
    {
        using var operationTime = BeginOperation();
        var before = Wanted.ToResource();
        var beforeNpcs = Wanted.Npcs();
        var (code, completed, step, grants) = Wanted.OnAdventureResolved(adventureId, contentId, dialogId);
        if (completed) Gameplay.Publish(new WantedResourcesChanged(before));
        if (completed) NotifyWantedNpcs(beforeNpcs);
        var delivery = completed ? GrantRewards(grants, EnmItemReason.EnmItemChangeWantedAdventure) : RewardDelivery.Empty;
        var optionResult = code == 0 ? Wanted.Adventures.Last(entry => entry.AdventureId == adventureId).OptionResult : 0;
        return new(code, completed, step, delivery, optionResult);
    }

    public (int Result, SCWantedStepNtf? Step, RewardDelivery Delivery) InteractWantedNpc(uint npcId)
    {
        using var operationTime = BeginOperation();
        var before = Wanted.ToResource();
        var beforeNpcs = Wanted.Npcs();
        var result = Wanted.InteractNpc(npcId);
        if (result.Result != 0) return (result.Result, null, RewardDelivery.Empty);

        Gameplay.Publish(new WantedResourcesChanged(before));
        NotifyWantedNpcs(beforeNpcs);
        return (0, result.Step, GrantRewards(result.Grants, EnmItemReason.EnmItemChangeNormal));
    }

    private void NotifyWantedNpcs(IReadOnlyList<CmdNpcData> before)
    {
        var current = Wanted.Npcs();
        var removed = before.Select(npc => npc.Id).Except(current.Select(npc => npc.Id)).ToArray();
        var added = current.Where(npc => !before.Any(previous => previous.Equals(npc))).ToArray();

        if (removed.Length > 0 || added.Length > 0)
            _changes.Add(new SCWantedNpcNtf { AddIds = { added }, RemoveIds = { removed } });
    }

    public (int Result, CmdWantedGoods? Goods) BuyWantedShopGood(uint shopId, uint goodsId, uint buyCount)
    {
        using var operationTime = BeginOperation();
        if (Battles.Current is not null) return ((int)EnmTextCode.EnmTextWrongParam, null);

        var before = Wanted.ToResource();
        var result = Wanted.BuyShopGood(shopId, goodsId, buyCount);
        if (result.Result == 0) Gameplay.Publish(new WantedResourcesChanged(before));
        return result;
    }

    public CmdWantedOneShop? QueryWantedShop(uint shopId)
    {
        using var operation = BeginOperation();
        return Battles.Current is null ? Wanted.ToShop(shopId) : null;
    }

    public int BuyWantedRevive(IReadOnlyList<ulong> characterIds)
    {
        using var operationTime = BeginOperation();
        var team = CurrentTeamMembers();
        var fallen = characterIds.Where(id => team.Contains(id) && Characters.Owns(id) && Characters.Hp(id) == 0).Distinct().ToList();

        if (fallen.Count == 0)
            return (int)EnmTextCode.EnmTextWantedReviveNotExists;
        if (fallen.Count != characterIds.Count) return (int)EnmTextCode.EnmTextWrongParam;

        if (Battles.Current is not null) return (int)EnmTextCode.EnmTextWrongParam;

        var before = Wanted.ToResource();
        var code = Wanted.ReviveCharacters((uint)fallen.Count);

        if (code == 0)
        {
            foreach (var instId in fallen)
            {
                Characters.SetHp(instId, (int)Math.Min(int.MaxValue, (long)Characters.MaxHp(instId) * assets.Wanted.ReviveMaxHp / 10_000));
                Characters.SetPermanentLiquid(instId, Characters.PermanentLiquidMax(instId));
            }
            Gameplay.Publish(new VitalsChanged(fallen));
            Gameplay.Publish(new WantedResourcesChanged(before));
        }
        return code;
    }

    public int WantedRecover()
    {
        using var operationTime = BeginOperation();

        if (Battles.Current is not null) return (int)EnmTextCode.EnmTextWrongParam;

        var beforeNpcs = Wanted.Npcs();
        var code = Wanted.UseRecovery();
        if (code != 0) return code;

        var team = CurrentTeamMembers().ToList();

        foreach (var instId in team)
        {
            Characters.SetHp(instId, Characters.MaxHp(instId));
            Characters.SetPermanentLiquid(instId, Characters.PermanentLiquidMax(instId));
        }

        Gameplay.Publish(new VitalsChanged(team));
        NotifyWantedNpcs(beforeNpcs);
        return 0;
    }

    public (int Result, SCWantedOver? Settlement, RewardDelivery? Delivery) WantedOver()
    {
        using var operationTime = BeginOperation();

        if (Battles.Current is not null)
        {
            Log.Flag("wanted over refused, battle still active");
            return ((int)EnmTextCode.EnmTextWrongParam, null, null);
        }
        var currencyId = Wanted.CurrencyId;
        // Settling empties the Catalyst bag and releases the team, so read the lineup first.
        var team = Wanted.IsRunning ? WantedRunTeam(Wanted.CurrentEntryId) : null;

        // Paid while the run still exists: the settlement reports the experience and points recorded on it.
        Wanted.Suspend(false);
        var stepRewards = Wanted.SettlementRewards();
        var stepDelivery = GrantRewards(stepRewards, EnmItemReason.EnmItemChangeWantedOver);

        var (code, settlement, grants) = Wanted.Over();

        if (code != 0)
            return (code, null, null);

        NotifyWantedCurrency(currencyId);
        if (Wanted.OutsideUpdate(settlement.WantedId) is { } update) _changes.Add(update);

        Tasks.ResetNamespace(TaskAssets.Wanted, assets.Hunts.QuestIds);

        ReconcileTemporaryTeam();

        var delivery = RewardDelivery.Combine([stepDelivery, GrantRewards(grants, EnmItemReason.EnmItemChangeWantedOver)]);
        settlement.AwardFirst.Clear();
        settlement.AwardFirst.AddRange(RewardItems(grants));
        settlement.AwardCommon.AddRange(RewardItems(stepRewards));
        if (settlement.Victory) Gameplay.Publish(new WantedCleared(settlement.WantedId));

        if (assets.BattlePasses.Exists(settlement.BattlePassId))
        {
            settlement.BattlePassTotalScore = BattlePasses.TotalExperience(settlement.BattlePassId);
        }

        if (team is not null)
        {
            settlement.TeamData = team.TeamData;
            settlement.CurTeam = team;
        }

        return (0, settlement, delivery);
    }

    /// <summary>The team of the run, also when the player ends it from outside while another team is active.</summary>
    private CurTeamData? WantedRunTeam(uint entryId) =>
        QueryTemporaryTeam((int)EnmTmpTeamType.Wanted, entryId) is { } members ?
            new CurTeamData {
                TeamType = (int)EnmTmpTeamType.Wanted,
                TeamSrc = new TeamSrc { Src = entryId },
                TeamData = members
            } :
            null;

    public (int Result, RewardDelivery Delivery, uint SpentStamina, IReadOnlyList<AwardShowRoundInfo> Rounds) WantedStaminaExchange(
        uint wantedId,
        uint times
    )
    {
        using var operationTime = BeginOperation();

        if (!Wanted.IsRunning || assets.Wanted.Entry(Wanted.CurrentEntryId) is not {} entry)
            return ((int)EnmTextCode.EnmTextWantedNotInWanted, RewardDelivery.Empty, 0, []);

        if (wantedId != Wanted.CurrentEntryId || times == 0)
            return ((int)EnmTextCode.EnmTextWrongParam, RewardDelivery.Empty, 0, []);

        if (!Wanted.CanRedeem)
            return ((int)EnmTextCode.EnmTextWrongParam, RewardDelivery.Empty, 0, []);

        // The client asks for the choice before the run starts, so a missing one is a bad request.
        var selected = Wanted.SelectedItems(entry.Id);
        if (entry.ChooseDropId != 0 && selected.Count == 0)
            return ((int)EnmTextCode.EnmTextWrongParam, RewardDelivery.Empty, 0, []);

        var spent = assets.Wanted.Poster(entry.WantedPosterId)?.OptionalAwardCost ?? 0;
        var totalCost = (ulong)spent * times;

        if (spent == 0 || totalCost > int.MaxValue || !assets.DropTable.Exists(entry.OptionalAward))
            return ((int)EnmTextCode.EnmTextWrongParam, RewardDelivery.Empty, 0, []);

        var code = Progress.SpendStamina((int)totalCost, UtcNow);
        if (code != 0) return (code, RewardDelivery.Empty, 0, []);

        var deliveries = new List<RewardDelivery>();
        var rounds = new List<AwardShowRoundInfo>();

        for (uint round = 0; round < times; round++)
        {
            var grants = assets.DropTable.Roll(entry.OptionalAward, RandomSources.Loot);
            // Every opening adds one of the selected items, each with the same chance.
            if (selected.Count != 0)
                grants = [.. grants, new ItemGrant(selected[RandomSources.Loot.Next(selected.Count)], 1)];

            var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeWantedExchange);
            deliveries.Add(delivery);

            rounds.Add(new AwardShowRoundInfo
                { Items = { delivery.Presentation.OfType<SCAwardShowNtf>().SelectMany(message => message.Items) } });
        }
        var beforeNpcs = Wanted.Npcs();
        Wanted.MarkRedeemed();
        NotifyWantedNpcs(beforeNpcs);
        Gameplay.Publish(new StaminaSpent((uint)totalCost));
        return (0, RewardDelivery.Combine(deliveries), (uint)totalCost, rounds);
    }
}
