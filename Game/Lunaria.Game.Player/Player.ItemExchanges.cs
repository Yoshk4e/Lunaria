using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

internal sealed record ItemExchangePlan(
    int Result,
    int FailIndex,
    IReadOnlyList<ItemExchangeEntryResult> Entries,
    IReadOnlyList<ItemGrant> Costs,
    IReadOnlyList<ItemGrant> Rewards
);

public sealed partial class Player
{
    private const int MaxExchangeEntries = (int)EnmSizeLimit.MaxCommonItemLen;

    private ItemExchangePlan PlanItemExchanges(IReadOnlyList<ItemExchangeEntry> entries)
    {
        if (entries.Count == 0 || entries.Count > MaxExchangeEntries)
            return new((int)EnmTextCode.EnmTextWrongParam, 0, [], [], []);

        var costs = new Dictionary<uint, uint>();
        var rewards = new Dictionary<uint, uint>();
        var results = new List<ItemExchangeEntryResult>();

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];

            if (assets.ItemEconomy.Exchange(entry.SrcItemId, entry.DesItemId) is not {} recipe || entry.DesItemCount == 0
                || entry.DesItemCount % recipe.DestItemCount != 0)
                return new((int)EnmTextCode.EnmTextMiniExchangeNotValid, index, [], [], []);

            var cost = (ulong)(entry.DesItemCount / recipe.DestItemCount) * recipe.NeedItemCount;

            if (!ItemEconomyAssets.AddAmount(costs, entry.SrcItemId, cost)
                || !ItemEconomyAssets.AddAmount(rewards, entry.DesItemId, entry.DesItemCount))
                return new((int)EnmTextCode.EnmTextWrongParam, index, [], [], []);

            var balance = assets.Items.MoneyTypeOf(entry.SrcItemId) is {} money ?
                (ulong)Math.Max(0, Wallet.Balance(money)) :
                Bag.CountOf(entry.SrcItemId);
            // The Lua planner reserves original holdings; outputs cannot fund later entries in this batch.
            if (balance < costs[entry.SrcItemId]) return new((int)EnmTextCode.EnmTextItemNotEnough, index, [], [], []);

            results.Add(new()
                { SrcItemId = entry.SrcItemId, SrcItemCount = (uint)cost, DesItemId = entry.DesItemId, DesItemCount = entry.DesItemCount });
        }

        return new(0, -1, results, costs.Select(pair => new ItemGrant(pair.Key, pair.Value)).ToArray(),
            rewards.Select(pair => new ItemGrant(pair.Key, pair.Value)).ToArray());
    }

    private int ApplyItemExchanges(ItemExchangePlan plan, EnmItemReason reason)
    {
        var items = plan.Costs.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is null).ToArray();

        var prices = plan.Costs.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is not null)
            .GroupBy(item => assets.Items.MoneyTypeOf(item.ItemId)!.Value)
            .Select(group => (MoneyType: group.Key, Amount: group.Sum(item => (long)item.Count))).ToArray();
        var code = Purchase(items, prices, () => 0, reason);
        if (code != 0) return code;

        var delivery = GrantRewards(plan.Rewards, reason);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        return 0;
    }

    public SCMiniItemExchangeRsp ExchangeItem(CSMiniItemExchangeReq request)
    {
        using var operation = BeginOperation();
        ExpireInventory(UtcNow);

        var plan = PlanItemExchanges([
            new() { SrcItemId = request.SrcItemId, DesItemId = request.DesItemId, DesItemCount = request.DesItemCount }
        ]);
        var code = plan.Result == 0 ? ApplyItemExchanges(plan, EnmItemReason.EnmItemChangeMiniExchange) : plan.Result;

        return new() {
            Result = code, SrcItemId = request.SrcItemId, DesItemId = request.DesItemId,
            SrcItemCount = code == 0 ? plan.Entries[0].SrcItemCount : 0, DesItemCount = code == 0 ? request.DesItemCount : 0
        };
    }

    public SCMiniMultiItemExchangeRsp ExchangeItems(IReadOnlyList<ItemExchangeEntry> entries)
    {
        using var operation = BeginOperation();
        ExpireInventory(UtcNow);
        var plan = PlanItemExchanges(entries);
        var code = plan.Result == 0 ? ApplyItemExchanges(plan, EnmItemReason.EnmItemChangeMiniMultiExchange) : plan.Result;
        return new() { Result = code, FailIndex = code == 0 ? -1 : Math.Max(0, plan.FailIndex), Results = { code == 0 ? plan.Entries : [] } };
    }
}
