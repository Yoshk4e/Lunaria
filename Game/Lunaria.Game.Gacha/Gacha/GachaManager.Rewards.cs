using Msg;

namespace Lunaria.Game.Gacha;

public sealed partial class GachaManager
{
    public GachaClaim ClaimRebates(uint id, uint through)
    {
        var state = State(id);
        var tiers = assets.Rebates(id);

        if (through > state.Total || through <= state.ClaimedRebateThrough || !tiers.Any(tier => tier.DrawCount == through))
            return new GachaClaim((int)EnmTextCode.EnmTextGachaRebateErr, []);

        var rewards = tiers.Where(tier => tier.DrawCount > state.ClaimedRebateThrough && tier.DrawCount <= through)
            .SelectMany(tier => tier.Items).ToArray();
        _pools[id] = state with { ClaimedRebateThrough = through };
        return new GachaClaim(0, rewards);
    }

    public GachaClaim ClaimSelfSelect(uint id, uint itemId)
    {
        var state = State(id);

        if (assets.Get(id) is not { Rules.SelfSelectDraws: > 0 } banner || state.SelfSelectClaimed
                                                                        || state.Total < banner.Rules.SelfSelectDraws ||
                                                                        !banner.FiveStarItems.Contains(itemId))
            return new GachaClaim((int)EnmTextCode.EnmTextGachaSelfSelectErr, []);

        _pools[id] = state with { SelfSelectClaimed = true };
        return new GachaClaim(0, [new(itemId, 1)]);
    }
}
