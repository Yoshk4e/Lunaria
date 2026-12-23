using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public sealed record DungeonRewardOutcome(
        int Result,
        RewardDelivery Delivery,
        IReadOnlyList<ItemGrant> Items,
        IReadOnlyList<ItemGrant> ExtraItems,
        IReadOnlyList<ItemGrant> ActivityItems
    );

    public DungeonRewardOutcome ClaimDungeonReward(ulong id, EnmRewardGetMethod method)
    {
        using var operation = BeginOperation();
        InstallQuestGates();
        var result = Dungeons.CheckClaim(id, method, UtcNow);
        if (result != 0) return new(result, RewardDelivery.Empty, [], [], []);

        var pending = Dungeons.PendingRewards.FirstOrDefault(row => row.DungeonId == id);
        var cost = Dungeons.ClaimCost(id, method);

        if (cost > int.MaxValue || cost > 0 && SpendDungeonStamina((uint)cost, UtcNow) != 0)
            return new((int)EnmTextCode.EnmTextStaminaNotEnough, RewardDelivery.Empty, [], [], []);

        var (items, extra) = Dungeons.Claim(id, method, RandomSources.Loot, UtcNow);

        var multiplier = method == EnmRewardGetMethod.EnmRewardGetMulti ?
            assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!.MultiReward :
            1u;

        var activity = method == EnmRewardGetMethod.EnmRewardGetGiveup ?
            [] :
            DungeonActivityRewards(id, pending!.SelectDropId, checked(pending.ContinuousTimes * multiplier));
        var delivery = GrantRewards(items.Concat(extra).Concat(activity), EnmItemReason.EnmItemChangeDungeonsEnd);

        if (cost > 0)
        {
            Gameplay.Publish(new StaminaChanged(Progress.Stamina));
            Gameplay.Publish(new StaminaSpent((uint)cost));
        }

        if (method != EnmRewardGetMethod.EnmRewardGetGiveup)
        {
            var members = CurrentTeamMembers();
            foreach (var member in members) SetTeamCharacterVitals(member, hp: TeamCharacterMaxHp(member));
            Gameplay.Publish(new VitalsChanged(members));
        }
        _changes.Add(Dungeons.ToDataNotification(UtcNow));
        return new(0, delivery, items, extra, activity);
    }
}
