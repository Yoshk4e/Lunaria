using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record FurnitureCount(uint Id, uint Count);
public sealed record FurnitureAttachment(uint Slot, uint Item, IReadOnlyList<FurnitureAttachment> Children);
public sealed record FurniturePlacement(uint Slot, uint Item, IReadOnlyList<FurnitureAttachment> Children);
public sealed record HouseFurniture(uint House, IReadOnlyList<FurniturePlacement> Placements);

public sealed record FurnitureSave
{
    public IReadOnlyList<FurnitureCount> Acquired { get; init; } = [];
    public IReadOnlyList<HouseFurniture> Houses { get; init; } = [];
}

public sealed partial class FurnitureManager(FurnitureAssets assets) : TrackedObject
{
    public const int MaximumAttachmentDepth = 3;
    private FurnitureSave __tracked_state = new();
    [Tracked] private partial FurnitureSave _state { get; set; }
    public FurnitureSave Save => _state;

    public IReadOnlyList<FurniturePlacement> Placements(uint house) => _state.Houses.FirstOrDefault(row => row.House == house)?.Placements
                                                                       ?? assets.Defaults(house).Select(row =>
                                                                           new FurniturePlacement(row.Slot, row.Item, [])).ToArray();

    public int CheckAcquire(uint id, uint count, Func<uint, bool> owned)
    {
        if (!assets.HasItem(id) || count == 0) return (int)EnmTextCode.EnmTextInvalidArgs;

        var current = _state.Acquired.FirstOrDefault(row => row.Id == id)?.Count ?? 0;

        if (Owned(owned).GetValueOrDefault(id) + count > uint.MaxValue ||
            current == 0 && _state.Acquired.Count >= (int)EnmSizeLimit.MaxFurnitureNum)
            return (int)EnmTextCode.EnmTextInvalidArgs;

        return 0;
    }

    public int Acquire(uint id, uint count, Func<uint, bool> owned)
    {
        var code = CheckAcquire(id, count, owned);
        if (code != 0) return code;

        var current = _state.Acquired.FirstOrDefault(row => row.Id == id)?.Count ?? 0;

        _state = _state with {
            Acquired = _state.Acquired.Where(row => row.Id != id).Append(new(id, current + count)).OrderBy(row => row.Id).ToArray()
        };
        return 0;
    }

    private Dictionary<uint, ulong> Owned(Func<uint, bool> owned) => _state.Acquired.Select(row => new FurnitureCount(row.Id, row.Count))
        .Concat(assets.Houses.Where(owned).SelectMany(assets.Defaults).Select(row => new FurnitureCount(row.Item, 1)))
        .GroupBy(row => row.Id).ToDictionary(group => group.Key, group => group.Aggregate(0UL, (sum, row) => sum + row.Count));

    private static IEnumerable<uint> Items(FurnitureAttachment node) => new[] { node.Item }.Concat(node.Children.SelectMany(Items));
    private static IEnumerable<uint> Items(FurniturePlacement node) => new[] { node.Item }.Concat(node.Children.SelectMany(Items));
    public bool IsPlaced(uint house, uint item) => Placements(house).SelectMany(Items).Contains(item);

    public static IEnumerable<uint> ChangedItems(IReadOnlyList<FurniturePlacement> before, IReadOnlyList<FurniturePlacement> after)
    {
        foreach (var row in after)
        {
            var previous = before.FirstOrDefault(old => old.Slot == row.Slot);

            if (previous?.Item != row.Item)
            {
                foreach (var item in Items(row)) yield return item;
            } else
                foreach (var item in ChangedAttachments(previous.Children, row.Children))
                    yield return item;
        }
    }

    private static IEnumerable<uint> ChangedAttachments(IReadOnlyList<FurnitureAttachment> before, IReadOnlyList<FurnitureAttachment> after)
    {
        foreach (var row in after)
        {
            var previous = before.FirstOrDefault(old => old.Slot == row.Slot);

            if (previous?.Item != row.Item)
            {
                foreach (var item in Items(row)) yield return item;
            } else
                foreach (var item in ChangedAttachments(previous.Children, row.Children))
                    yield return item;
        }
    }

    private Dictionary<uint, ulong> Used(Func<uint, bool> owned, HouseFurniture? replacement = null) => assets.Houses.Where(owned)
        .SelectMany(house => replacement?.House == house ? replacement.Placements : Placements(house)).SelectMany(Items)
        .GroupBy(id => id).ToDictionary(group => group.Key, group => checked((ulong)group.Count()));

    public IReadOnlyList<FurnitureInventoryInfo> Inventory(Func<uint, bool> owned)
    {
        var used = Used(owned);

        return Owned(owned).OrderBy(pair => pair.Key).Select(pair => new FurnitureInventoryInfo {
            FurnitureId = pair.Key,
            Count = checked((uint)pair.Value), UsedCount = checked((uint)used.GetValueOrDefault(pair.Key))
        }).ToArray();
    }

    public InteriorFurnitureData Interior(uint house, Func<uint, bool> owned) => new() {
        Placements = { Placements(house).Select(ToProto) }, Inventory = { Inventory(owned) }
    };

    public int Place(uint house, IReadOnlyList<FurniturePlacement> changes, Func<uint, bool> owned)
    {
        if (!owned(house)) return (int)EnmTextCode.EnmTextHouseNotBuy;

        if (!assets.HasHouse(house) || changes.Count == 0 || changes.Count > (int)EnmSizeLimit.MaxFurniturePosPerHouse
            || changes.Select(row => row.Slot).Distinct().Count() != changes.Count || changes.Any(row => !Valid(house, row)))
            return (int)EnmTextCode.EnmTextInvalidArgs;

        var touched = changes.Select(row => row.Slot).ToHashSet();

        var next = new HouseFurniture(house,
            Placements(house).Where(row => !touched.Contains(row.Slot)).Concat(changes).OrderBy(row => row.Slot).ToArray());
        if (next.Placements.Count > (int)EnmSizeLimit.MaxFurniturePosPerHouse) return (int)EnmTextCode.EnmTextInvalidArgs;

        var counts = Owned(owned);
        if (Used(owned, next).Any(pair => counts.GetValueOrDefault(pair.Key) < pair.Value)) return (int)EnmTextCode.EnmTextItemNotEnough;

        _state = _state with { Houses = _state.Houses.Where(row => row.House != house).Append(next).OrderBy(row => row.House).ToArray() };
        return 0;
    }

    private bool Valid(uint house, FurniturePlacement row) =>
        assets.CanPlace(house, row.Slot, row.Item) && ValidChildren(row.Item, row.Children, 1);

    private bool ValidChildren(uint parent, IReadOnlyList<FurnitureAttachment> children, int depth) =>
        children.Count <= (int)EnmSizeLimit.MaxFurnitureAttachedNum && (children.Count == 0 || depth < MaximumAttachmentDepth)
                                                                    && children.Select(row => row.Slot).Distinct().Count() == children.Count
                                                                    && children.All(row =>
                                                                        assets.CanAttach(parent, row.Slot, row.Item) &&
                                                                        ValidChildren(row.Item, row.Children, depth + 1));

    public void Load(FurnitureSave state, Func<uint, bool> owned)
    {
        if (state.Acquired.Count > (int)EnmSizeLimit.MaxFurnitureNum || state.Acquired.Select(row => row.Id).Distinct().Count() !=
                                                                     state.Acquired.Count
                                                                     || state.Acquired.Any(row => row.Count == 0 || !assets.HasItem(row.Id)) ||
                                                                     state.Houses.Count > (int)EnmSizeLimit.MaxFurnitureInteriorHouseNum
                                                                     || state.Houses.Select(row => row.House).Distinct().Count() !=
                                                                     state.Houses.Count
                                                                     || state.Houses.Any(row => !owned(row.House) ||
                                                                         !assets.HasHouse(row.House) ||
                                                                         row.Placements.Count > (int)EnmSizeLimit.MaxFurniturePosPerHouse
                                                                         || row.Placements.Select(item => item.Slot).Distinct().Count() !=
                                                                         row.Placements.Count ||
                                                                         row.Placements.Any(item => !Valid(row.House, item))))
            throw new InvalidDataException("Invalid saved furniture inventory or placements");

        var previous = _state;
        _state = state;
        var counts = Owned(owned);

        if (Used(owned).Any(pair => counts.GetValueOrDefault(pair.Key) < pair.Value))
        {
            _state = previous;
            throw new InvalidDataException("Saved furniture usage exceeds ownership");
        }
        AcceptLoadedState();
    }

    private static FurnitureAttachedInfo ToProto(FurnitureAttachment row) => new()
        { AttachedId = row.Slot, FurnitureId = row.Item, SubAttachedList = { row.Children.Select(ToProto) } };

    private static FurniturePlacementInfo ToProto(FurniturePlacement row) => new()
        { PositionId = row.Slot, FurnitureId = row.Item, AttachedList = { row.Children.Select(ToProto) } };
}
