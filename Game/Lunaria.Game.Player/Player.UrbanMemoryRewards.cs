using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCUrbanMemorySubmitResponse SubmitUrbanMemory(uint id, IReadOnlyList<ItemGrant> items)
    {
        using var operation = BeginOperation();
        var reply = new SCUrbanMemorySubmitResponse { UrbanMemoryId = id };
        var district = assets.Memories.District(id);

        if (district is null) reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryInvalidRegion;
        else if (items.Count == 0 || items.Select(item => item.ItemId).Distinct().Count() != items.Count
                                  || items.Any(item => item.Count == 0 || !district.SubmitItemGroup.Contains(item.ItemId)))
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemorySubmitItemInvalid;
        if (reply.Result != 0) return reply;

        var exp = items.Aggregate(0UL, (sum, item) => checked(sum + (ulong)item.Count * district!.ItemExp));

        if (exp > Memories.RemainingExperience(id))
        {
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryInvalidLevel;
            return reply;
        }
        var previousLevel = Memories.District(id).Level;

        reply.Result = Purchase(items, [], () => {
            var state = Memories.Gain(id, exp);
            reply.NewLevel = state.Level;
            reply.NewExperience = state.Experience;
            return 0;
        }, EnmItemReason.EnmItemChangeUse);
        if (reply.Result == (int)EnmTextCode.EnmTextItemNotEnough) reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryItemNotEnough;
        if (reply.Result != 0) return reply;

        if (reply.NewLevel > previousLevel)
            _changes.Add(new SCUrbanMemoryLevelUpNtf {
                UrbanMemoryId = id, OldLevel = previousLevel, NewLevel = reply.NewLevel,
                NewExperience = reply.NewExperience, Reason = EnmLevelUpReason.EnmLurReasonSubmit
            });
        reply.SubmittedItems.AddRange(items.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        RefreshGlobalUnlocks();
        return reply;
    }

    public SCUrbanMemoryClaimLevelRewardResponse ClaimUrbanMemoryRewards(uint id)
    {
        using var operation = BeginOperation();
        var reply = new SCUrbanMemoryClaimLevelRewardResponse { UrbanMemoryId = id };

        if (assets.Memories.District(id) is null) reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryInvalidRegion;
        else if (Memories.District(id) is not { Level: > 0 } state || state.ClaimedLevels.Count >= state.Level)
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryNoRewardToClaim;
        if (reply.Result != 0) return reply;

        var levels = Memories.ClaimLevels(id);

        var delivery = GrantRewards(levels.SelectMany(level => assets.Memories.LevelRewards(id, level)),
            EnmItemReason.EnmItemChangeUrbanMemoryLevelUpReward);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);

        reply.RewardedList.AddRange(levels.Select(level => new UrbanMemoryRewardInfo
            { UrbanMemoryId = id, Level = level, IsRewarded = true }));
        return reply;
    }

    public SCUrbanMemoryGetTrackRsp UrbanMemoryTrack() => new() { TrackedCoreCollectionId = Memories.Save.TrackedCore };

    public SCUrbanMemorySetTrackRsp SetUrbanMemoryTrack(ulong id)
    {
        var reply = new SCUrbanMemorySetTrackRsp();

        if (id != 0 && (!assets.Memories.IsCoreInstance(id) || Collections.Get(id)?.Status
                is EnmCollectionStatus.EcsCollected or EnmCollectionStatus.EcsDestroyed))
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryInvalidParam;
        else Memories.SetTrack(id);
        reply.TrackedCoreCollectionId = Memories.Save.TrackedCore;
        return reply;
    }
}
