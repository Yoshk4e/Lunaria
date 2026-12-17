namespace Lunaria.Game.Inventory;

public readonly record struct ItemStackKey(uint ItemId, uint ExpireTime) : IComparable<ItemStackKey>
{
    public int CompareTo(ItemStackKey other)
    {
        var item = ItemId.CompareTo(other.ItemId);
        return item != 0 ? item : ExpireTime.CompareTo(other.ExpireTime);
    }
}
