using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class BalatroManager
{
    public int Buy(uint index)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;

        if ((EnmBalatroRunStatus)run.RunStatus != Playing || (EnmBalatroBlindStatus)run.BlindStatus != Shopping)
            return (int)EnmTextCode.EnmTextBalatroWrongBlindStatus;
        if (index >= run.ShopItems.Count) return (int)EnmTextCode.EnmTextBalatroInvalidItemIndex;

        var item = run.ShopItems[(int)index];
        if (item.IsSold) return (int)EnmTextCode.EnmTextBalatroItemAlreadySold;

        var price = assets.Price((BalatroItemType)item.ItemType, item.ItemId, (BalatroEdition)item.Edition, buy: true);
        if (run.Gold < price) return (int)EnmTextCode.EnmTextBalatroNotEnoughGold;

        var inventory = run.Inventory.Append(new BalatroInventoryItem {
            ItemType = item.ItemType, ItemId = item.ItemId,
            Count = 1, Edition = item.Edition, IsEternal = item.IsEternal
        }).ToArray();
        if (!ValidInventory(inventory, run.LevelId)) return (int)EnmTextCode.EnmTextBalatroInventoryFull;

        run.Gold -= checked((int)price);
        run.Inventory.Clear();
        run.Inventory.Add(inventory);
        item.IsSold = true;
        Store(run);
        return 0;
    }

    public int RefreshShop(Random random)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;

        if ((EnmBalatroRunStatus)run.RunStatus != Playing || (EnmBalatroBlindStatus)run.BlindStatus != Shopping)
            return (int)EnmTextCode.EnmTextBalatroWrongBlindStatus;

        var cost = (ulong)assets.RefreshCost + (ulong)assets.RefreshCostAdd * run.ShopRefreshCount;
        if ((ulong)run.Gold < cost) return (int)EnmTextCode.EnmTextBalatroNotEnoughGold;

        run.Gold -= checked((int)cost);
        run.ShopRefreshCount++;
        run.ShopItems.Clear();
        run.ShopItems.Add(assets.RollShop(run, random, jokerUnlocked, useFirstPlayShop: false));
        _state = _state with { TotalRefreshes = checked(_state.TotalRefreshes + 1) };
        Store(run);
        return 0;
    }

    public int SyncInventory(IReadOnlyList<BalatroInventoryItem> inventory)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;

        if ((EnmBalatroRunStatus)run.RunStatus != Playing || (EnmBalatroBlindStatus)run.BlindStatus == BlindPlaying)
            return (int)EnmTextCode.EnmTextBalatroWrongBlindStatus;
        if (!ValidInventory(inventory, run.LevelId)) return (int)EnmTextCode.EnmTextInvalidArgs;

        run.Inventory.Clear();
        run.Inventory.Add(inventory);
        Store(run);
        return 0;
    }

    public int Sell(BalatroItemType type, uint id)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if ((EnmBalatroRunStatus)run.RunStatus != Playing) return (int)EnmTextCode.EnmTextBalatroWrongRunStatus;

        var item = run.Inventory.FirstOrDefault(row => row.ItemType == (uint)type && row.ItemId == id);
        if (item is null) return (int)EnmTextCode.EnmTextBalatroItemNotFound;
        if (item.IsEternal) return (int)EnmTextCode.EnmTextBalatroItemEternal;

        var price = assets.Price(type, id, (BalatroEdition)item.Edition, buy: false);
        if ((long)run.Gold + price > int.MaxValue) return (int)EnmTextCode.EnmTextInvalidArgs;

        run.Gold += checked((int)price);
        run.Inventory.Remove(item);
        RecordInventoryGoldDelta(run, checked((int)price));
        Store(run);
        return 0;
    }

    public int Use(BalatroItemType type, uint id, Random random)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if ((EnmBalatroRunStatus)run.RunStatus != Playing) return (int)EnmTextCode.EnmTextBalatroWrongRunStatus;

        var item = run.Inventory.FirstOrDefault(row => row.ItemType == (uint)type && row.ItemId == id);

        if (item is null || type is not (BalatroItemType.Planet or BalatroItemType.Tarot or BalatroItemType.Spectral))
            return (int)EnmTextCode.EnmTextBalatroItemNotFound;

        var beforeGold = run.Gold;
        var code = ApplyConsumable(run, type, id, random);
        if (code != 0) return code;

        run.Inventory.Remove(item);
        RecordInventoryGoldDelta(run, run.Gold - beforeGold);
        Store(run);
        return 0;
    }

    private void RecordInventoryGoldDelta(BalatroRunInfo run, int goldDelta)
    {
        var appliedDelta = _state.AppliedBlindGoldDelta;

        if ((EnmBalatroBlindStatus)run.BlindStatus == BlindPlaying)
            appliedDelta = checked(appliedDelta + goldDelta);

        _state = _state with {
            TotalGoldGained = checked(_state.TotalGoldGained + (ulong)Math.Max(0, goldDelta)),
            AppliedBlindGoldDelta = appliedDelta
        };
    }

    private int ApplyConsumable(BalatroRunInfo run, BalatroItemType type, uint id, Random random)
    {
        // Deck and hand effects are applied by Lua and retained in the client snapshot.
        const int HermitBonusLimit = 20, ImmolateGold = 20;
        var gold = (long)run.Gold;
        if (type == BalatroItemType.Tarot && id == (uint)BalatroTarot.TheHermit) gold += Math.Min(run.Gold, HermitBonusLimit);
        if (type == BalatroItemType.Spectral && id == (uint)BalatroSpectral.Immolate) gold += ImmolateGold;

        if (type == BalatroItemType.Spectral && id == (uint)BalatroSpectral.Wraith)
        {
            var joker = new BalatroInventoryItem {
                ItemType = (uint)BalatroItemType.Joker, ItemId = assets.WraithJoker(random),
                Edition = (uint)BalatroEdition.Normal, Count = 1
            };
            if (!ValidInventory(run.Inventory.Append(joker).ToArray(), run.LevelId)) return (int)EnmTextCode.EnmTextBalatroInventoryFull;

            run.Inventory.Add(joker);
            gold = 0;
        }
        if (gold > int.MaxValue) return (int)EnmTextCode.EnmTextInvalidArgs;

        run.Gold = checked((int)gold);
        return 0;
    }
}
