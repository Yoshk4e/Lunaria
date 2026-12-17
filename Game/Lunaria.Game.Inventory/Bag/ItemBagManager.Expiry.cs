using Lunaria.Game.Resources;

namespace Lunaria.Game.Inventory;

public sealed partial class ItemBagManager
{
    public IReadOnlyList<ItemGrant> SweepExpired(DateTimeOffset now)
    {
        var expired = _stacks.Values.Where(stack => stack.ExpireTime != 0 && stack.ExpireTime <= now.ToUnixTimeSeconds()).ToArray();
        var rewards = expired.SelectMany(stack => assets.Inventory.ExpiryRewards(stack.ItemId, stack.Count))
            .GroupBy(grant => grant.ItemId)
            .Select(group => new ItemGrant(group.Key, checked((uint)group.Sum(grant => (long)grant.Count)))).ToArray();
        foreach (var stack in expired)
        {
            var key = new ItemStackKey(stack.ItemId, stack.ExpireTime);
            _stacks.Remove(key);
            MarkChanged(key);
        }
        return rewards;
    }
}
