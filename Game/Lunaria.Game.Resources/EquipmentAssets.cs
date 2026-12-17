using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class EquipmentAssets
{
    private const uint BasisPoints = 10_000;
    private readonly GameData _assets;
    private readonly Dictionary<EquipmentConstant, uint> _constants;
    private readonly Dictionary<uint, uint> _items;

    public EquipmentAssets(GameData assets)
    {
        _assets = assets;
        _constants = assets.PEquipmentConstConfig.Values.ToDictionary(row => row.Key, row => row.Value);
        _items = assets.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.AddEquipment && row.Param.Count > 0)
            .GroupBy(row => row.Param[0]).ToDictionary(group => group.Key, group => group.Min(row => row.Id));
        InitializeEquipment();
        InitializeEnchantment();
    }

    public bool Exists(uint id) => _main.ContainsKey(id) || _sub.ContainsKey(id);
    public bool IsMain(uint id) => _main.ContainsKey(id);
    public IReadOnlyList<uint> SubSlots => _sub.Values.Select(row => row.Slot).Distinct().Order().ToArray();
    public uint Capacity(uint id) => _assets.Inventory.Capacity(ItemId(id));
    public uint ItemId(uint id) => _items.TryGetValue(id, out var item) ? item
        : throw new ResourceException("P_ItemTable.json", $"equipment {id} has no item");
    public uint Slot(uint id) => IsMain(id) ? _constants[EquipmentConstant.MainEquipmentSlot] : Require(_sub, id, "P_SubEquipmentTable.json").Slot;
    public uint Level(uint id) => IsMain(id) ? _main[id].EquipmentLevel : Require(_sub, id, "P_SubEquipmentTable.json").EquipmentLevel;
    public uint Rare(uint id) => _rarities[id];
    public uint Suit(uint id) => _sub.TryGetValue(id, out var row) ? row.SuitId : 0;
    public int EnchantSlots => _enchantSlotCount;
    public uint MaxDecomposeCount => (uint)decimal.Parse(_assets.PDecomposeConstTable.Values
        .Single(row => row.Key == DecomposeConstant.MaxDecomposeCount).Value, CultureInfo.InvariantCulture);

    public EquipmentAttributeRow Attributes(uint id) => IsMain(id) ? _main[id]
        : Require(_groups, Require(_sub, id, "P_SubEquipmentTable.json").AttributeGroupId, "P_SubEquipmentAttrGroupTable.json");
    public int SubAttributeCount(uint id) => Attributes(id).SubAttributes.Take(_subAttributeCount).Count(attribute => attribute.Name.Length > 0);
    public uint RefineMax(uint id) => _constants[IsMain(id) ? EquipmentConstant.MainEquipmentRefineLevelMax : EquipmentConstant.SubEquipmentRefineLevelMax];
    public uint RefineCostMax(uint id) => _constants[IsMain(id) ? EquipmentConstant.MainEquipmentRefineCostCountMax : EquipmentConstant.SubEquipmentRefineCostCountMax];
    public bool MatchingFeed(uint target, uint feed) => IsMain(target) == IsMain(feed)
        && (IsMain(target) ? target == feed : Level(target) == Level(feed) && Rare(target) == Rare(feed) && Suit(target) == Suit(feed));

    public EquipmentCost RefineCost(uint id, uint commonItems, uint copies)
    {
        var main = IsMain(id);
        var item = _constants[main ? EquipmentConstant.MainEquipmentRefineCostItemID : EquipmentConstant.SubEquipmentRefineCostItemID];
        var currency = _constants[main ? EquipmentConstant.MainEquipmentRefineCostMoneyType : EquipmentConstant.SubEquipmentRefineCostMoneyType];
        var money = _constants[main ? EquipmentConstant.MainEquipmentRefineCostMoneyCount : EquipmentConstant.SubEquipmentRefineCostMoneyCount];
        return new(commonItems == 0 ? [] : [new ItemGrant(item, commonItems)],
            checked((int)currency), (long)money * (commonItems + copies));
    }

    public EquipmentCost EnchantCost() => new(
        [new ItemGrant(_constants[EquipmentConstant.MainEquipmentEnchantCostItemID], _constants[EquipmentConstant.MainEquipmentEnchantCostItemCount])],
        checked((int)_constants[EquipmentConstant.MainEquipmentEnchantCostMoneyType]), _constants[EquipmentConstant.MainEquipmentEnchantCostMoneyCount]);

    public IReadOnlyList<ItemGrant> Decompose(uint id, IReadOnlyList<uint> refinements, uint enchantCount)
    {
        var items = IsMain(id) ? _main[id].DecomposeItems : _sub[id].DecomposeItems;
        var multiplier = 1 + refinements.Sum(level => (long)level);
        var grants = items.Select(entry => ParseGrant(entry, multiplier)).ToList();
        if (IsMain(id))
        {
            var refund = (uint)decimal.Ceiling((decimal)enchantCount * _constants[EquipmentConstant.MainEquipmentEnchantCostItemCount]
                * _constants[EquipmentConstant.MainEquipmentEnchantRecycleRate] / BasisPoints);
            if (refund > 0)
                grants.Add(new(_constants[EquipmentConstant.MainEquipmentEnchantCostItemID], refund));
        }
        return grants;
    }

    private static ItemGrant ParseGrant(string entry, long multiplier)
    {
        var parts = entry.Split('=');
        if (parts.Length != 2 || !uint.TryParse(parts[0], out var item) || !uint.TryParse(parts[1], out var count))
            throw new ResourceException("equipment decomposition", $"invalid reward {entry}");
        return new(item, checked((uint)(count * multiplier)));
    }

    private static T Require<T>(IReadOnlyDictionary<uint, T> rows, uint id, string table) where T : class =>
        rows.TryGetValue(id, out var row) ? row : throw new ResourceException(table, $"missing row {id}");
}
