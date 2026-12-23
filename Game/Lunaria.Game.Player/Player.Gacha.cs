using Lunaria.Game.Characters;
using Lunaria.Game.Gacha;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed record GachaDelivery(IReadOnlyList<ItemIdCount> Cost, IReadOnlyList<GachaPoolInfo> Pools, RewardDelivery Rewards);

public sealed partial class Player
{
    private bool InGachaTutorial => Tasks.Processing.Values.Any(state => state.CurrentStep.StepId == assets.Gacha.Tutorial.StepId);

    private bool GachaLocked(uint id) => !HasReachedTaskStep(assets.Gacha.Tutorial.StepId, completed: false)
                                         || InGachaTutorial && id != assets.Gacha.Tutorial.PoolId;

    public (int Code, GachaDelivery? Delivery) DoGacha(uint id, bool multi, DateTimeOffset now, Random random)
    {
        using var operationTime = BeginOperation(now);
        ExpireInventory(now);
        var code = Gacha.CheckDraw(id, multi, now);
        if (code != 0) return (code, null);

        if (GachaLocked(id) || InGachaTutorial && multi)
            return ((int)EnmTextCode.EnmTextGachaTaskGuideLocked, null);

        var banner = assets.Gacha.Get(id)!;

        var possibleNewCharacters = banner.FiveStarItems.Concat(banner.FourStarItems)
            .Select(assets.Gacha.CharacterOf).Where(character => character != 0 && Characters.InstanceOf(character) is null).Distinct()
            .Count();

        if (Characters.Count + Math.Min(multi ? GachaAssets.MultiDrawCount : 1, possibleNewCharacters) > CharacterManager.MaxCharacters)
            return ((int)EnmTextCode.EnmTextCountGroupLimit, null);

        var cost = banner.Cost(multi, GachaCurrencyBalance);
        if (cost is null) return ((int)EnmTextCode.EnmTextGachaCostErr, null);

        var items = cost.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is null).ToArray();

        var prices = cost.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is not null)
            .GroupBy(item => assets.Items.MoneyTypeOf(item.ItemId)!.Value)
            .Select(group => (group.Key, group.Sum(item => (long)item.Count))).ToArray();
        uint? tutorialItem = InGachaTutorial ? assets.Gacha.Tutorial.ItemId : null;
        IReadOnlyList<PullOutcome> outcomes = [];

        code = Purchase(items, prices, () => {
            outcomes = Gacha.Pull(id, multi, now, random, tutorialItem);
            return 0;
        }, EnmItemReason.EnmItemChangeGachaCost);
        if (code != 0) return (code, null);

        var rewards = DeliverGachaRewards(outcomes, EnmItemReason.EnmItemChangeGachaReward);
        // The story uses a purchase objective for its guided draw.
        if (tutorialItem is {} awarded) RecordTaskEvent(ServerTarget.BuyItem, awarded);

        return (0, new GachaDelivery(cost.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }).ToArray(),
            assets.Gacha.Banners.Where(other => other.Family == banner.Family)
                .Select(other => Gacha.PoolInfo(other.Id, now, GachaLocked(other.Id))).ToArray(), rewards));
    }

    private ulong GachaCurrencyBalance(uint id) =>
        assets.Items.MoneyTypeOf(id) is {} type ? (ulong)Math.Max(0, Wallet.Balance(type)) : Bag.CountOf(id);

    public SCGetPoolInfo GetPoolInfo(IEnumerable<uint> ids, DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);
        var requested = ids.Distinct().ToArray();

        return new SCGetPoolInfo {
            Result = requested.Length > (int)EnmSizeLimit.MaxGachaPoolNums ? (int)EnmTextCode.EnmTextWrongParam : 0,
            PoolInfo = {
                requested.Length > (int)EnmSizeLimit.MaxGachaPoolNums ?
                    [] :
                    (requested.Length == 0 ? assets.Gacha.Banners.Select(banner => banner.Id) : requested)
                    .Select(id => Gacha.PoolInfo(id, now, GachaLocked(id)))
            },
            IsFirstGacha = !Gacha.HasSingleDraw, IsFirstMult = !Gacha.HasMultiDraw
        };
    }

    public (SCGachaRebateClaimRsp Response, RewardDelivery Rewards) ClaimGachaRebates(uint id, uint through)
    {
        using var operationTime = BeginOperation();
        if (GachaLocked(id)) return (new() { Result = (int)EnmTextCode.EnmTextGachaTaskGuideLocked }, RewardDelivery.Empty);

        var claim = Gacha.ClaimRebates(id, through);

        return (new() { Result = claim.Result },
            claim.Result == 0 ? GrantRewards(claim.Items, EnmItemReason.EnmItemChangeGachaRebateReward) : RewardDelivery.Empty);
    }

    public (SCGachaSelfSelectClaimRsp Response, RewardDelivery Rewards) ClaimGachaSelfSelect(uint id, uint selected)
    {
        using var operationTime = BeginOperation();
        if (GachaLocked(id)) return (new() { Result = (int)EnmTextCode.EnmTextGachaTaskGuideLocked }, RewardDelivery.Empty);

        if (Characters.InstanceOf(assets.Gacha.CharacterOf(selected)) is null && Characters.Count >= CharacterManager.MaxCharacters)
            return (new() { Result = (int)EnmTextCode.EnmTextCountGroupLimit }, RewardDelivery.Empty);

        var claim = Gacha.ClaimSelfSelect(id, selected);

        return (new() { Result = claim.Result },
            claim.Result == 0 ?
                DeliverGachaRewards([new PullOutcome(selected, assets.Gacha.RarityOf(selected), false)],
                    EnmItemReason.EnmItemChangeGachaSelfSelectReward) :
                RewardDelivery.Empty);
    }
}
