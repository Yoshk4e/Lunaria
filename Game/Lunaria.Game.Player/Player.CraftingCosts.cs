using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

internal sealed record CraftingCostPlan(int Code, IReadOnlyList<ItemGrant> Items, IReadOnlyList<(int MoneyType, long Amount)> Prices);

public sealed partial class Player
{
    private CraftingCostPlan PlanCraftingCosts(CSComposeExecute request)
    {
        var recipe = assets.Crafting.Recipe(request.RecipeId)!;
        if (request.ComposeTimes == 0) return new((int)EnmTextCode.EnmTextComposeTimesInvalid, [], []);

        if (request.ConsumeGroups.Count != recipe.ComposeCostId.Count
            || request.ConsumeGroups.Select(group => group.ConsumeId).Distinct().Count() != request.ConsumeGroups.Count)
            return new((int)EnmTextCode.EnmTextComposeCostMismatch, [], []);

        var totals = new Dictionary<uint, uint>();

        foreach (var group in request.ConsumeGroups)
        {
            if (!recipe.ComposeCostId.Contains(group.ConsumeId) || assets.Crafting.Cost(group.ConsumeId) is not {} cost)
                return new((int)EnmTextCode.EnmTextComposeCostMismatch, [], []);

            if (group.Items.Count == 0 || group.Items.Count > cost.CostItemId.Count
                                       || group.Items.Select(item => item.ItemId).Distinct().Count() != group.Items.Count
                                       || group.Items.Any(item => item.Count == 0 || !cost.CostItemId.Contains(item.ItemId)))
                return new((int)EnmTextCode.EnmTextComposeItemIdInvalid, [], []);

            if (group.Items.Aggregate(0UL, (sum, item) => sum + item.Count) != cost.CostItemCount)
                return new((int)EnmTextCode.EnmTextComposeItemCountMismatch, [], []);

            foreach (var item in group.Items)
            {
                var total = (ulong)item.Count * request.ComposeTimes + totals.GetValueOrDefault(item.ItemId);
                if (total > uint.MaxValue) return new((int)EnmTextCode.EnmTextComposeTimesInvalid, [], []);

                totals[item.ItemId] = (uint)total;
            }
        }
        var coin = (ulong)recipe.MoneyCostCount * request.ComposeTimes;
        if (coin > long.MaxValue) return new((int)EnmTextCode.EnmTextComposeTimesInvalid, [], []);

        var payment = assets.Items.SplitCosts(totals.Select(pair => new ItemGrant(pair.Key, pair.Value)),
            coin == 0 ? [] : [((int)MoneyType.Coins, (long)coin)]);
        return new(0, payment.Items, payment.Prices);
    }
}
