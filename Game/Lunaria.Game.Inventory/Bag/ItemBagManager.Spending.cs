using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Inventory;

public sealed partial class ItemBagManager : TrackedObject
{
    public int Remove(uint itemId, uint count, uint expireTime = 0)
    {
        if (count == 0)
            return 0;

        if (CountOf(itemId, expireTime) < count)
            return (int)EnmTextCode.EnmTextItemNotEnough;

        foreach (var stack in Spendable(itemId, expireTime))
        {
            var taken = Math.Min(count, stack.Count);
            stack.Count -= taken;
            count -= taken;
            var key = new ItemStackKey(stack.ItemId, stack.ExpireTime);
            if (stack.Count == 0) _stacks.Remove(key);
            MarkChanged(key);
            if (count == 0) break;
        }
        return 0;
    }

    private IEnumerable<ItemStack> Spendable(uint itemId, uint expireTime) => _stacks.Values
        .Where(stack => stack.ItemId == itemId && IsEffective(stack) && (expireTime == 0 || stack.ExpireTime == expireTime))
        .OrderBy(stack => stack.ExpireTime == 0 ? uint.MaxValue : stack.ExpireTime).ToArray();

    public IReadOnlyList<ItemStack> CaptureCost(IReadOnlyList<ItemGrant> cost)
    {
        var spent = new List<ItemStack>();
        foreach (var group in cost.GroupBy(grant => grant.ItemId))
        {
            var remaining = checked((uint)group.Sum(grant => (long)grant.Count));
            if (remaining == 0) continue;
            foreach (var stack in Spendable(group.Key, 0))
            {
                var taken = Math.Min(remaining, stack.Count);
                spent.Add(new ItemStack { ItemId = stack.ItemId, ExpireTime = stack.ExpireTime, Count = taken, IsNew = stack.IsNew });
                remaining -= taken;
                if (remaining == 0) break;
            }
        }
        return spent;
    }

    public void RestoreCost(IEnumerable<ItemStack> spent)
    {
        foreach (var stack in spent)
        {
            var key = new ItemStackKey(stack.ItemId, stack.ExpireTime);
            if (_stacks.TryGetValue(key, out var existing)) existing.Count = checked(existing.Count + stack.Count);
            else _stacks[key] = stack;
            MarkChanged(key);
        }
    }

    public bool CanAfford(IEnumerable<ItemGrant> cost) =>
        cost.GroupBy(grant => grant.ItemId)
            .All(group => CountOf(group.Key) >= group.Aggregate(seed: 0ul, (sum, grant) => sum + grant.Count));

    public int RemoveAll(IReadOnlyList<ItemGrant> cost)
    {
        if (!CanAfford(cost))
            return (int)EnmTextCode.EnmTextItemNotEnough;

        foreach (var grant in cost)
        {
            Remove(grant.ItemId, grant.Count);
        }

        return 0;
    }
}
