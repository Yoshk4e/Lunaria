using Msg;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public int InventoryCapacity => Bag.CellCap;

    public uint InventoryCount(uint itemId) =>
        assets.Wanted.RunCurrencies.Contains(itemId) ? WantedCurrencyCount(itemId) : Bag.CountOf(itemId);

    /// <summary>Normal purchase balance from the wallet or bag, without counting owned instances.</summary>
    public ulong SpendableItemCount(uint itemId) =>
        assets.Items.MoneyTypeOf(itemId) is {} currency ? (ulong)Math.Max(0, Wallet.Balance(currency)) : Bag.CountOf(itemId);

    public SCMotiveQuery MotiveData(uint page) => Motives.Query(page);
    public IReadOnlyList<(uint CdType, long ReadyUnix)> InventoryCooldowns() => Cooldowns.Active();

    internal bool InventoryFullFor(uint itemId)
    {
        if (assets.Items.Get(itemId) is not {} item) return false;

        if ((ItemUseType)item.UseType == ItemUseType.AddMotive)
            return Motives.Count >= Motives.Capacity;

        if (item.EquipmentId is {} equipment && assets.Equipment.Exists(equipment))
        {
            var main = assets.Equipment.IsMain(equipment);
            return Equipment.All.Count(entry => assets.Equipment.IsMain(entry.Tid) == main) >= assets.Inventory.Capacity(itemId);
        }
        return Bag.IsFullFor(itemId);
    }

    public ulong OwnedItemCount(uint itemId)
    {
        if (assets.Wanted.RunCurrencies.Contains(itemId)) return WantedCurrencyCount(itemId);
        if (assets.Items.MoneyTypeOf(itemId) is {} currency) return (ulong)Math.Max(0, Wallet.Balance(currency));

        return Bag.CountOf(itemId) + (ulong)Motives.All.Count(m => m.ItemId == itemId)
                                   + (ulong)Equipment.All.Count(entry => assets.Equipment.ItemId(entry.Tid) == itemId)
                                   + (ulong)SilverCreatures.Creatures.Values.Count(c => c.ItemId == itemId);
    }

    public IReadOnlyList<CmdItem> InventoryItems()
    {
        using var operationTime = BeginOperation();
        ExpireInventory(UtcNow);

        return Bag.ItemsData().Where(item => !assets.Wanted.RunCurrencies.Contains(item.ItemId))
            .Concat(assets.Wanted.RunCurrencies.Select(WantedCurrencyItem)).ToArray();
    }

    private void ExpireInventory(DateTimeOffset now)
    {
        var cells = Bag.CellsUsed;
        var rewards = Bag.SweepExpired(now);
        if (Bag.CellsUsed == cells) return;

        Gameplay.Publish(new BagChanged(EnmItemReason.EnmItemChangeExpireClear));
        GrantExpiredItemRewards(rewards);
    }

    private bool ConvertExpiredGrant(ItemGrant grant, DateTimeOffset now)
    {
        if (assets.Items.Get(grant.ItemId) is not { TimeLimitType: ItemTimeLimitType.Absolute } item
            || assets.Inventory.Expiry(item, now) > now.ToUnixTimeSeconds()) return false;

        GrantExpiredItemRewards(assets.Inventory.ExpiryRewards(grant.ItemId, grant.Count));
        return true;
    }

    private void GrantExpiredItemRewards(IReadOnlyList<ItemGrant> rewards)
    {
        if (rewards.Count == 0) return;

        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeExpireClear);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
    }

    internal IReadOnlyList<CmdItem> DrainInventoryChanges()
    {
        var items = Bag.ChangedItemsData().ToArray();
        Bag.DrainChanged();
        return items;
    }
}
