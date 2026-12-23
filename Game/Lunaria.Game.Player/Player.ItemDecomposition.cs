using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCDecomposeItem DecomposeItems(IReadOnlyList<ItemIdCount> items)
    {
        using var operation = BeginOperation();
        ExpireInventory(UtcNow);

        if (items.Count == 0 || items.Count > assets.ItemEconomy.MaxDecomposeEntries)
            return new() { Result = (int)EnmTextCode.EnmTextDecomposeCountExceed };

        if (items.Select(item => item.ItemId).Distinct().Count() != items.Count || items.Any(item => item.Count == 0))
            return new() { Result = (int)EnmTextCode.EnmTextWrongParam };

        var rewards = new Dictionary<uint, uint>();

        foreach (var item in items)
        {
            if (assets.ItemEconomy.Decomposition(item.ItemId) is not {} recipe)
                return new() { Result = (int)EnmTextCode.EnmTextWrongParam };

            foreach (var grant in recipe)
                if (!ItemEconomyAssets.AddAmount(rewards, grant.ItemId, (ulong)grant.Count * item.Count))
                    return new() { Result = (int)EnmTextCode.EnmTextWrongParam };
        }
        var costs = items.Select(item => new ItemGrant(item.ItemId, item.Count)).ToArray();
        var code = Purchase(costs, [], () => 0, EnmItemReason.EnmItemChangeDecomposeItems);
        if (code != 0) return new() { Result = code };

        var grants = rewards.Select(pair => new ItemGrant(pair.Key, pair.Value)).ToArray();
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeDecomposeItems);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        return new() { RewardItems = { grants.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) } };
    }
}
