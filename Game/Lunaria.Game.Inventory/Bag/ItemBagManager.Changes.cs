using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Inventory;

/// <summary>Inventory notifications stay queued after persistence accepts changes.</summary>
public sealed partial class ItemBagManager : TrackedObject
{
    [Untracked]
    private readonly HashSet<ItemStackKey> _changed = [];

    private void MarkChanged(ItemStackKey key) => _changed.Add(key);

    /// <summary>Emptied cells are sent with count 0 so the client removes them.</summary>
    public IReadOnlyList<CmdItem> ChangedItemsData() =>
        _changed
            .Select(key => _stacks.TryGetValue(key, out var stack) ? ToData(stack) : new CmdItem {
                ItemId = key.ItemId, ItemNum = 0, IsNew = false, ExpireTime = key.ExpireTime
            })
            .ToList();

    public IReadOnlyList<ItemStackKey> DrainChanged()
    {
        if (_changed.Count == 0)
            return [];

        var ids = _changed.ToList();
        _changed.Clear();
        return ids;
    }

    public IReadOnlyList<ItemStackKey> TakeChangedCells() => DrainChanged();
}
