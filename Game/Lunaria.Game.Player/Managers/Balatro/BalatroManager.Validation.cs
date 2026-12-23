using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Lunaria.Proto.BalatroClient;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class BalatroManager
{
    private bool ValidInventory(IReadOnlyCollection<BalatroInventoryItem> inventory, uint level)
    {
        if (inventory.Count > (int)EnmSizeLimit.MaxBalatroInventoryLen || inventory.Any(row => row.Count != 1
                || !assets.HasItem((BalatroItemType)row.ItemType, row.ItemId)
                || row.ItemType == (uint)BalatroItemType.Joker && !Enum.IsDefined((BalatroEdition)row.Edition)
                || row.ItemType != (uint)BalatroItemType.Joker && (row.IsEternal || row.Edition > (uint)BalatroEdition.Normal))) return false;

        var negative = inventory.Count(row => row.ItemType == (uint)BalatroItemType.Joker && row.Edition == (uint)BalatroEdition.Negative);

        return negative <= assets.MaxNegative && (ulong)inventory.Count(row => row.ItemType == (uint)BalatroItemType.Joker)
                                              <= assets.JokerSlots(level) + (ulong)negative * assets.NegativeSlots
                                              && inventory.Count(row =>
                                                  row.ItemType is (uint)BalatroItemType.Tarot or (uint)BalatroItemType.Spectral) <=
                                              assets.MaxConsumableSlots;
    }

    public static bool ValidSnapshot(ByteString bytes)
    {
        if (bytes.Length > (int)EnmSizeLimit.MaxBalatroSnapshotLen) return false;

        try
        {
            var snapshot = ClientSnapshot.Parser.ParseFrom(bytes);

            return snapshot.PlayedHands.All(hand => Enum.IsDefined((BalatroHand)hand))
                   && snapshot.EditionCards.All(row => Enum.IsDefined((BalatroEdition)row.Edition))
                   && snapshot.HandLevels.All(row => Enum.IsDefined((BalatroHand)row.HandType));
        }
        catch (InvalidProtocolBufferException)
        {
            return false;
        }
    }

    private static bool ValidSettlementRecords(CSBalatroEndReq request, BalatroRunInfo run) =>
        request.PlayedHands.All(row => Enum.IsDefined((BalatroHand)row.Type) && row.Count > 0)
        && request.EditionCards.All(row => Enum.IsDefined((BalatroEdition)row.Edition) && row.Count > 0)
        && ValidSnapshot(run.ClientSnapshot);

    private bool ValidRun(BalatroRunInfo run)
    {
        if (assets.Level(run.LevelId) is null || run.RunUid == 0 || run.RoundIndex == 0 || run.Gold < 0
            || (EnmBalatroRunStatus)run.RunStatus is not (Playing or Win or Lose or Gateway)
            || !Enum.IsDefined((EnmBalatroBlindStatus)run.BlindStatus) || !ValidSnapshot(run.ClientSnapshot)
            || !ValidInventory(run.Inventory, run.LevelId) || run.ShopItems.Count > (int)EnmSizeLimit.MaxBalatroShopItemLen) return false;

        return ((EnmBalatroRunStatus)run.RunStatus == Win || assets.Round(run.LevelId, run.RoundIndex) is not null)
               && run.ShopItems.All(row => assets.HasItem((BalatroItemType)row.ItemType, row.ItemId)
                                           && (row.ItemType != (uint)BalatroItemType.Joker || Enum.IsDefined((BalatroEdition)row.Edition)));
    }
}
