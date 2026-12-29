using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class EquipmentAssets
{
    private Dictionary<uint, PMainEquipmentTable> _main = [];
    private Dictionary<uint, PSubEquipmentTable> _sub = [];
    private Dictionary<uint, PSubEquipmentAttrGroupTable> _groups = [];
    private Dictionary<(uint Id, uint Level), uint> _refinements = [];
    private Dictionary<(uint Id, uint Rare, uint Level), uint> _scales = [];
    private Dictionary<uint, PMainEquipmentEnchantTable> _enchants = [];
    private Dictionary<(uint Id, uint Level), uint> _enchantFactors = [];
    private Dictionary<uint, PSubEquipmentSuitTable> _suits = [];
    private Dictionary<uint, uint> _rarities = [];
    private int _mainAttributeCount;
    private int _subAttributeCount;
    private int _enchantSlotCount;

    private void InitializeEquipment()
    {
        _main = _assets.PMainEquipmentTable.Values.ToDictionary(row => row.Id);
        _sub = _assets.PSubEquipmentTable.Values.ToDictionary(row => row.Id);
        _groups = _assets.PSubEquipmentAttrGroupTable.Values.ToDictionary(row => row.Id);
        _refinements = _assets.PMainEquipmentRefineTable.Values
            .ToDictionary(row => (row.RefineId, row.SubAttributeLevel), row => row.SubAttributeScale);
        _scales = _assets.PSubEquipmentAttrScaleTable.Values
            .ToDictionary(row => (row.ScaleId, row.Rare, row.EquipmentLevel), row => row.AttributeScale);
        _enchants = _assets.PMainEquipmentEnchantTable.Values.ToDictionary(row => row.Id);
        _enchantFactors = _assets.PMainEquipmentEnchantLvTable.Values
            .ToDictionary(row => (row.UpgradeId, row.Level), row => row.Factor);
        _suits = _assets.PSubEquipmentSuitTable.Values.ToDictionary(row => row.Id);
        _rarities = _assets.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.AddEquipment && row.Param.Count > 0)
            .GroupBy(row => row.Param[0]).ToDictionary(group => group.Key, group => checked((uint)group.First().Rare));
        _mainAttributeCount = checked((int)_constants[EquipmentConstant.MainAttributeCountMax]);
        _subAttributeCount = checked((int)_constants[EquipmentConstant.SubAttributeCountMax]);
        _enchantSlotCount = checked((int)_constants[EquipmentConstant.MainEquipmentEnchantSlotCountMax]);
    }

    public IEnumerable<AttributeModifier> Modifiers(IEnumerable<EquipmentLoadout> loadouts)
    {
        var result = new List<AttributeModifier>();
        var suits = new Dictionary<uint, int>();
        foreach (var loadout in loadouts)
        {
            if (_main.TryGetValue(loadout.EquipmentId, out var main))
            {
                result.AddRange(Attributes(main, loadout.Refinements));
                result.AddRange(EnchantModifiers(loadout.Enchants));
                if (main.AffixAttributeType.Length > 0)
                    result.Add(_assets.Inside.Modifier(main.AffixAttributeType, main.AffixAttributeValue));
                continue;
            }
            var equipment = Require(_sub, loadout.EquipmentId, "P_SubEquipmentTable.json");
            var group = Require(_groups, equipment.AttributeGroupId, "P_SubEquipmentAttrGroupTable.json");
            result.AddRange(Attributes(group, loadout.Refinements, equipment));
            if (equipment.SuitId != 0)
                suits[equipment.SuitId] = suits.GetValueOrDefault(equipment.SuitId) + 1;
        }
        foreach (var (id, pieces) in suits)
        {
            var suit = Require(_suits, id, "P_SubEquipmentSuitTable.json");
            if (suit.PieceCount.Where((count, index) => index < suit.AffixId.Count).Any(count => count <= pieces))
                result.AddRange(NamedModifiers(suit.AttributeType, suit.AttributeValue));
        }
        return result;
    }

    private IEnumerable<AttributeModifier> Attributes(EquipmentAttributeRow row, IReadOnlyList<uint> refinements, PSubEquipmentTable? equipment = null)
    {
        var main = row.MainAttributes.Take(_mainAttributeCount).ToArray();
        for (var index = 0; index < main.Length; index++)
        {
            if (main[index].Name.Length == 0)
                continue;
            uint scale = BasisPoints;
            if (equipment is not null && row is PSubEquipmentAttrGroupTable group)
            {
                var scaleId = group.MainAttributeScaleId[index];
                scale = _scales.GetValueOrDefault((scaleId, _rarities[equipment.Id], equipment.EquipmentLevel), BasisPoints);
            }
            yield return _assets.Inside.Modifier(main[index].Name, (decimal)main[index].Value * scale / BasisPoints);
        }
        var sub = row.SubAttributes.Take(_subAttributeCount).Where(attribute => attribute.Name.Length > 0).ToArray();
        for (var index = 0; index < sub.Length; index++)
        {
            var scale = index < refinements.Count && index < row.SubAttributeRefineId.Count
                ? _refinements.GetValueOrDefault((row.SubAttributeRefineId[index], refinements[index]), BasisPoints) : BasisPoints;
            yield return _assets.Inside.Modifier(sub[index].Name, (decimal)sub[index].Value * scale / BasisPoints);
        }
    }

    /// <summary>Levels that the enchantments add to each skill type.</summary>
    public IReadOnlyDictionary<uint, uint> SkillLevels(IEnumerable<EquipmentLoadout> loadouts)
    {
        var result = new Dictionary<uint, uint>();
        foreach (var (enchant, factor) in loadouts.SelectMany(loadout => ActiveEnchants(loadout.Enchants)))
        {
            if (enchant.SkillType.Count != enchant.SkillLevel.Count)
                throw new ResourceException("P_MainEquipmentEnchantTable.json", $"skill type/level lengths differ at {enchant.Id}");
            foreach (var (type, level) in enchant.SkillType.Zip(enchant.SkillLevel))
                result[type] = result.GetValueOrDefault(type) + level * factor / BasisPoints;
        }
        return result;
    }

    private IEnumerable<AttributeModifier> EnchantModifiers(IReadOnlyList<EquipmentEnchant> slots) =>
        ActiveEnchants(slots).SelectMany(row => NamedModifiers(row.Enchant.AttributeType, row.Enchant.AttributeValue, row.Factor));

    private IEnumerable<(PMainEquipmentEnchantTable Enchant, uint Factor)> ActiveEnchants(IReadOnlyList<EquipmentEnchant> slots)
    {
        var seen = new HashSet<uint>();
        for (var index = 0; index < Math.Min(slots.Count, _enchantSlotCount); index++)
        {
            var id = slots[index].Id;
            if (id == 0 || !seen.Add(id))
                continue;
            var enchant = Require(_enchants, id, "P_MainEquipmentEnchantTable.json");
            yield return (enchant, _enchantFactors.GetValueOrDefault((enchant.UpgradeId, slots[index].Level), BasisPoints));
        }
    }

    private IEnumerable<AttributeModifier> NamedModifiers(IReadOnlyList<string> names, IReadOnlyList<int> values, uint factor = BasisPoints)
    {
        if (names.Count != values.Count)
            throw new ResourceException("trial equipment", "attribute name/value lengths differ");
        return names.Select((name, index) => _assets.Inside.Modifier(name, decimal.Floor((decimal)values[index] * factor / BasisPoints)));
    }
}
