using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResAffinityGift GiveAffinityGifts(ulong uid, IReadOnlyList<ItemGrant> items, bool isInvite)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        ExpireInventory(UtcNow);
        var code = CheckAffinityCharacter(uid);
        var reply = new SCResAffinityGift { Result = code, TotalRemainingDayGiftCnt = Affinities.RemainingGifts };
        if (code != 0) return reply;

        if (items.Count == 0 || items.Count > assets.Affinity.GiftTypeCount ||
            items.Select(item => item.ItemId).Distinct().Count() != items.Count)
        {
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return reply;
        }
        var character = Characters.Get(uid)!;
        var before = Affinities.Level(uid);
        var plan = Affinities.PlanGift(new(uid, character.CharacterId, items, isInvite), AffinityTaskFinished);
        reply.Result = plan.Result;
        if (plan.Result != 0) return reply;

        reply.Result = Purchase(items, [], () => {
            Affinities.Apply(plan);
            return 0;
        }, EnmItemReason.EnmItemChangeAffinityGift);
        if (reply.Result != 0) return reply;

        var gifts = new List<ItemGrant>();
        RecordAffinityStages(uid, before);
        if (plan.ReturnRolls > 0) RecordAffinityMemory(uid, AffinityEventType.FirstReturnGift);

        for (ulong roll = 0; roll < plan.ReturnRolls; roll++)
            gifts.AddRange(assets.DropTable.Roll(assets.Affinity.Setting(AffinityConstant.ReturnGiftDropId), RandomSources.Loot));
        var delivery = GrantRewards(gifts, EnmItemReason.EnmItemChangeAffinityGift);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
        var count = items.Aggregate(0UL, (sum, item) => checked(sum + item.Count));
        RecordTaskEvent(ServerTarget.AffinityGift, character.CharacterId, checked((uint)count));

        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.AffinityGiftCount)
            .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.AffinityGiftCountToChar, character.CharacterId))
            .Concat(assets.Unlocks.CountEvents(GlobalEventSub.AffinityGiftDailyCount))
            .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.AffinityGiftDailyCount, character.CharacterId)), count);

        if (Affinities.Level(uid) > before)
            RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.AffinityLevelUp), Affinities.Level(uid) - before);
        reply.AffinityInfo = ToAffinityInfo(uid);
        reply.TotalRemainingDayGiftCnt = Affinities.RemainingGifts;
        reply.TaskGiftCnt = Affinities.TaskQuota(character.CharacterId);
        reply.Items.AddRange(gifts.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        RefreshGlobalUnlocks();
        RefreshLetters();
        return reply;
    }

    public SCResAffinityReward ClaimAffinityRewards(ulong uid)
    {
        using var operation = BeginOperation();
        var reply = new SCResAffinityReward { Result = CheckAffinityCharacter(uid) };
        if (reply.Result != 0) return reply;

        var state = Affinities.Get(uid);

        if (state.ClaimedLevel >= state.Level)
        {
            reply.Result = (int)EnmTextCode.EnmTextAffinityAlreadyClaimed;
            return reply;
        }
        var rewards = assets.Affinity.Rewards(Characters.Get(uid)!.CharacterId, state.ClaimedLevel, state.Level);
        Affinities.ClaimLevels(uid);
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeAffinityLevelReward);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
        reply.AffinityInfo = ToAffinityInfo(uid);
        reply.Items.AddRange(rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        return reply;
    }
}
