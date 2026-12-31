using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Inventory;

public sealed partial class ItemBagManager : TrackedObject
{
    public ItemAddResult Add(uint itemId, uint count)
    {
        if (count == 0)
            return ItemAddResult.Rejected((int)EnmTextCode.EnmTextItemUseZero);

        var limit = assets.Items.HoldLimit(itemId);

        if (limit == 0)
        {
            Log.Flag("bag grant refused for item {ItemId}, no valid holding limit", itemId);
            return ItemAddResult.Rejected((int)EnmTextCode.EnmTextTableNotFound);
        }

        var expiry = assets.Inventory.Expiry(assets.Items.Get(itemId)!, Now);
        if (expiry != 0 && expiry <= Now.ToUnixTimeSeconds())
            return ItemAddResult.Rejected((int)EnmTextCode.EnmTextWrongParam);
        var key = new ItemStackKey(itemId, expiry);
        var occupiesNewCell = !_stacks.ContainsKey(key);

        if (occupiesNewCell && IsFullFor(itemId))
        {
            Log.Stage("bag grant refused for item {ItemId} count {Count}, no free cell", itemId, count);
            return ItemAddResult.Rejected((int)EnmTextCode.EnmTextPackageFull);
        }

        _stacks.TryGetValue(key, out var existing);
        var held = CountOf(itemId);
        var room = limit - Math.Min(held, limit);
        var stored = Math.Min(count, room);
        var discarded = assets.Items.Get(itemId)!.LimitDiscard == ItemLimitOverflow.Discard ? count - stored : 0;
        var overflow = count - stored - discarded;
        if (overflow > 0)
            Log.Stage("bag grant limited for item {ItemId}, held {Held}, requested {Requested}, stored {Stored}, overflow {Overflow}, limit {Limit}",
                itemId, held, count, stored, overflow, limit);

        if (discarded > 0)
            Log.Stage("bag grant discarded {Count} excess units of item {ItemId} at holding limit {Limit}", discarded, itemId, limit);
        if (stored == 0)
        {
            if (discarded > 0) return new ItemAddResult(Code: 0, Stored: 0, Overflow: 0, discarded);
            return new ItemAddResult((int)EnmTextCode.EnmTextItemHoldMax, Stored: 0, overflow);
        }

        if (existing is null)
        {
            existing = new ItemStack { ItemId = itemId, ExpireTime = expiry, Count = 0 };
            _stacks[key] = existing;
        }

        existing.Count += stored;
        if (_obtained.Add(itemId)) existing.IsNew = true;

        MarkChanged(key);

        return new ItemAddResult(
            overflow == 0 ? 0 : (int)EnmTextCode.EnmTextItemHoldMax, stored, overflow, discarded);
    }

    public IReadOnlyList<ItemGrant> AddAll(IEnumerable<ItemGrant> grants)
    {
        var undelivered = new List<ItemGrant>();

        foreach (var grant in grants)
        {
            var result = Add(grant.ItemId, grant.Count);
            var missed = grant.Count - result.Stored - result.Discarded;

            if (missed > 0)
                undelivered.Add(new ItemGrant(grant.ItemId, missed));
        }

        return undelivered;
    }
}
