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

        var prices = new Dictionary<int, long> { [(int)MoneyType.Coins] = (long)coin };
        var items = new List<ItemGrant>();

        foreach (var (id, count) in totals)
        {
            if (assets.Items.MoneyTypeOf(id) is {} money) prices[money] = checked(prices.GetValueOrDefault(money) + count);
            else items.Add(new(id, count));
        }
        return new(0, items, prices.Where(pair => pair.Value > 0).Select(pair => (pair.Key, pair.Value)).ToArray());
    }
}
