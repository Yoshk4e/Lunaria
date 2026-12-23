using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class FurnitureAssets
{
    private readonly GameData _data;
    private readonly Dictionary<uint, PHomeDecorationItemTable> _items;
    private readonly Dictionary<uint, PHomeDecorationSlotTable> _slots;
    private readonly Dictionary<uint, PHomeDecorationContainerSlot> _containers;
    private readonly Dictionary<uint, HashSet<uint>> _houseSlots;
    private readonly Dictionary<uint, uint> _tokens;
    private readonly Dictionary<uint, Rarity> _rarities;
    private readonly Dictionary<uint, CHomeDecorationSoftTable> _interactions;

    internal FurnitureAssets(GameData data)
    {
        _data = data;
        _items = data.PHomeDecorationItemTable.Values.ToDictionary(row => row.Id);
        _slots = data.PHomeDecorationSlotTable.Values.ToDictionary(row => row.Id);
        _containers = data.PHomeDecorationContainerSlot.Values.ToDictionary(row => row.Id);
        var maps = data.PHomeDecorationMapTable.Values.ToDictionary(row => row.Id);

        _houseSlots = data.Butlers.Houses.ToDictionary(id => id, id => maps[data.Butlers.Interior(id)!.Id].SlotIds
            .Where(slot => !_slots[slot].MountType.Contains(HomeDecorationMountType.AIButler)).ToHashSet());

        _tokens = data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.ConvertFurniture)
            .ToDictionary(row => row.Id,
                row => row.Param is [var id] ? id : throw new ResourceException("P_ItemTable.json", $"Invalid furniture token {row.Id}"));

        _rarities = data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.ConvertFurniture)
            .GroupBy(row => row.Param[0]).ToDictionary(group => group.Key, group => (Rarity)group.First().Rare);
        _interactions = data.CHomeDecorationSoftTable.Values.ToDictionary(row => row.Id);

        if (_tokens.Values.Any(id => !_items.ContainsKey(id)) ||
            _items.Values.Any(row => row.ContainerSlotIds.Any(id => !_containers.ContainsKey(id))))
            throw new ResourceException("Furniture catalogs", "Unknown token target or attached furniture slot");
    }

    public IEnumerable<uint> Houses => _houseSlots.Keys;
    public bool HasHouse(uint id) => _houseSlots.ContainsKey(id);
    public bool HasItem(uint id) => _items.ContainsKey(id);
    public uint? Token(uint item) => _tokens.TryGetValue(item, out var id) ? id : null;
    public PHomeDecorationItemTable? Item(uint id) => _items.GetValueOrDefault(id);

    public bool Matches(uint item, IReadOnlyList<string> args) => _items.TryGetValue(item, out var row)
                                                                  && (args.Count == 0 || InteriorTaskAssets.MatchesComparison(args[0],
                                                                      (uint)_rarities.GetValueOrDefault(item)))
                                                                  && (args.Count < 2 || MatchesMountType(args[1], row.MountType));

    private static bool MatchesMountType(string filter, HomeDecorationMountType type)
    {
        var types = UnlockAssets.NumericArgs([filter]);
        return types.Contains(0UL) || types.Contains((ulong)type);
    }

    public IEnumerable<EventRequirement> Events(UnlockAssets unlocks, GlobalEventSub type, uint item) =>
        unlocks.EventsOfSubType(type).Where(rule => Matches(item, rule.Args));

    public bool CanInteract(uint item, uint character) => _items.TryGetValue(item, out var row)
                                                          && _interactions.TryGetValue(row.SourceConfigId, out var interaction)
                                                          && interaction.MountType == row.MountType
                                                          && interaction.InteractionActionType == HomeDecorationInteractionActionType.Scenario
                                                          && (interaction.InteractionAllowCharacterIds.Count == 0 ||
                                                              interaction.InteractionAllowCharacterIds.Contains(character))
                                                          && !interaction.InteractionForbiddenCharacterIds.Contains(character);

    public IReadOnlyList<DefaultFurniturePlacement> Defaults(uint house) => _data.Butlers.DefaultFurniture(house);

    public bool CanPlace(uint house, uint slot, uint item) => _houseSlots.TryGetValue(house, out var slots) && slots.Contains(slot)
        && _items.TryGetValue(item, out var definition) && _slots[slot].MountType.Contains(definition.MountType);

    public bool CanAttach(uint parent, uint slot, uint child) => _items.TryGetValue(parent, out var owner) &&
                                                                 owner.ContainerSlotIds.Contains(slot)
                                                                 && _items.TryGetValue(child, out var item) &&
                                                                 _containers.TryGetValue(slot, out var rule) &&
                                                                 rule.MountTypes.Contains(item.MountType)
                                                                 && (rule.SizeType == HomeDecorationSizeType.None ||
                                                                     rule.SizeType == item.SizeType);
}
