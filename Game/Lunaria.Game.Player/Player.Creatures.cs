using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCSilverCreatureRsp SilverCreatureData()
    {
        using var operationTime = BeginOperation();
        RefreshSilverCreatureLevels();
        return SilverCreatures.Query();
    }

    public (SCSilverCreatureRewardRsp Response, RewardDelivery Delivery) ClaimSilverCreatureInstituteRewards()
    {
        using var operationTime = BeginOperation();
        if (SilverCreatures.ClaimedLevel >= SilverCreatures.InstituteLevel)
            return (new SCSilverCreatureRewardRsp {
                Result = (int)EnmTextCode.EnmTextSilverCreatureNoCanClaimReward, ClaimedLevel = SilverCreatures.ClaimedLevel
            }, RewardDelivery.Empty);
        var rewards = SilverCreatures.ClaimRewards();
        var response = new SCSilverCreatureRewardRsp { Result = 0, ClaimedLevel = SilverCreatures.ClaimedLevel };
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeSilverCreatureInstituteLevelReward);
        NotifySilverCreatureInstitute();
        return (response, delivery);
    }

    private void NotifySilverCreatureInstitute() => _changes.Add(new SCSilverCreatureInstituteChangeNtf {
        InstituteInfo = SilverCreatures.InstituteInfo()
    });

    private void RefreshSilverCreatureLevels()
    {
        var updated = SilverCreatures.RefreshLevels(Progress.WorldLevel);
        if (updated.Count > 0)
            _changes.Add(new SCSilverCreatureLevelUpNtf { SilverCreatureList = { updated } });
    }

    private void RetryStoredCreatures()
    {
        var collected = new List<SilverCreatureInfo>();
        var stored = Bag.All().Where(stack => assets.Items.Get(stack.ItemId) is { AutoUse: true, UseType: (int)ItemUseType.AddSilverCreature }).ToArray();
        foreach (var stack in stored)
        {
            uint added = 0;
            while (added < stack.Count && SilverCreatures.TryCollect(stack.ItemId, Guid, Progress.WorldLevel) is { } creature)
            {
                collected.Add(creature);
                added++;
            }
            if (added == 0) continue;
            Bag.Remove(stack.ItemId, added, stack.ExpireTime);
            Gameplay.Publish(new CreatureAcquired(stack.ItemId, added));
        }
        if (collected.Count == 0) return;
        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeNormal));
        Gameplay.Publish(new CreatureRosterChanged(collected));
    }
}
