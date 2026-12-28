using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCFurnitureGetInventoryRsp FurnitureInventory() => new() { Inventory = { Furniture.Inventory(Houses.IsOwned) } };

    internal void NotifyFurnitureInventory() =>
        _changes.Add(new SCFurnitureInventoryNtf { Inventory = { Furniture.Inventory(Houses.IsOwned) } });

    private int ConvertFurniture(uint item, uint count)
    {
        if (assets.Furniture.Token(item) is not { } id) return (int)EnmTextCode.EnmTextInvalidArgs;

        var code = Furniture.Acquire(id, count, Houses.IsOwned);

        if (code == 0)
        {
            RedPoints.Add((uint)ServerRedPoint.HouseFurnitureNew, [id]);
            NotifyFurnitureInventory();
            RecordProgress(assets.Furniture.Events(assets.Unlocks, GlobalEventSub.InteriorCollectFurniture, id), count);
        }
        return code;
    }

    public SCFurnitureSaveHousePlacementRsp SaveHouseFurniture(CSFurnitureSaveHousePlacementReq request)
    {
        using var operation = BeginOperation();
        if (request.HouseId > uint.MaxValue) return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        if (request.Placements.Count > (int)EnmSizeLimit.MaxFurniturePosPerHouse ||
            request.Placements.Any(row => !ValidAttachmentShape(row.AttachedList, 1)))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var placements = request.Placements
            .Select(row => new FurniturePlacement(row.PositionId, row.FurnitureId, Attachments(row.AttachedList))).ToArray();
        var previous = assets.Furniture.HasHouse((uint)request.HouseId) ? Furniture.Placements((uint)request.HouseId) : [];
        var code = Furniture.Place((uint)request.HouseId, placements, Houses.IsOwned);

        if (code == 0)
        {
            NotifyFurnitureInventory();

            foreach (var group in FurnitureManager.ChangedItems(previous, placements).GroupBy(id => id))
                RecordProgress(assets.Furniture.Events(assets.Unlocks, GlobalEventSub.InteriorChangeFurniture, group.Key),
                    checked((uint)group.Count()));
        }
        return new() { Result = code };
    }

    private static bool ValidAttachmentShape(IEnumerable<FurnitureAttachedInfo> nodes, int depth) =>
        depth <= FurnitureManager.MaximumAttachmentDepth
        && nodes.Take((int)EnmSizeLimit.MaxFurnitureAttachedNum + 1).Count() <= (int)EnmSizeLimit.MaxFurnitureAttachedNum
        && nodes.Where(row => row.FurnitureId != 0)
            .All(row => row.SubAttachedList.Count == 0 || ValidAttachmentShape(row.SubAttachedList, depth + 1));

    private static IReadOnlyList<FurnitureAttachment> Attachments(IEnumerable<FurnitureAttachedInfo> nodes) => nodes
        .Where(row => row.FurnitureId != 0)
        .Select(row => new FurnitureAttachment(row.AttachedId, row.FurnitureId, Attachments(row.SubAttachedList))).ToArray();
}
