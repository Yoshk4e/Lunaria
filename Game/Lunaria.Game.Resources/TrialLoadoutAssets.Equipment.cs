using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class TrialLoadoutAssets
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
        _mainAttributeCount = int.Parse(_assets.PEquipmentConstConfig.Values.Single(row => row.Key == "MainAttributeCountMax").Value, CultureInfo.InvariantCulture);
        _subAttributeCount = int.Parse(_assets.PEquipmentConstConfig.Values.Single(row => row.Key == "SubAttributeCountMax").Value, CultureInfo.InvariantCulture);
        _enchantSlotCount = int.Parse(_assets.PEquipmentConstConfig.Values.Single(row => row.Key == "MainEquipmentEnchantSlotCountMax").Value, CultureInfo.InvariantCulture);
    }

    private IEnumerable<AttributeModifier> EquipmentModifiers(PTmpTrainingGroupTable training)
    {
        var result = new List<AttributeModifier>();
        if (training.MainEquipmentDataId != 0)
        {
            var loadout = Require(_mainLoadouts, training.MainEquipmentDataId, "P_TmpMainEquipmentTable.json");
            var equipment = Require(_main, loadout.EquipmentId, "P_MainEquipmentTable.json");
            result.AddRange(Attributes(equipment, loadout.RefineLevel));
            result.AddRange(EnchantModifiers(loadout));
            if (equipment.AffixAttributeType.Length > 0)
                result.Add(_assets.Inside.Modifier(equipment.AffixAttributeType, equipment.AffixAttributeValue));
        }
        var suits = new Dictionary<uint, int>();
        foreach (var id in new[] { training.SubEquipmentId1, training.SubEquipmentId2, training.SubEquipmentId3, training.SubEquipmentId4 }.Where(id => id != 0))
        {
            var loadout = Require(_subLoadouts, id, "P_TmpSubEquipmentTable.json");
            var equipment = Require(_sub, loadout.EquipmentId, "P_SubEquipmentTable.json");
            var group = Require(_groups, equipment.AttributeGroupId, "P_SubEquipmentAttrGroupTable.json");
            result.AddRange(Attributes(group, loadout.RefineLevel, equipment));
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

    private IEnumerable<AttributeModifier> EnchantModifiers(PTmpMainEquipmentTable loadout)
    {
        var seen = new HashSet<uint>();
        for (var index = 0; index < Math.Min(loadout.EnchantId.Count, _enchantSlotCount); index++)
        {
            var id = loadout.EnchantId[index];
            if (id == 0 || !seen.Add(id))
                continue;
            var enchant = Require(_enchants, id, "P_MainEquipmentEnchantTable.json");
            var level = index < loadout.EnchantLevel.Count ? loadout.EnchantLevel[index] : 0u;
            var factor = _enchantFactors.GetValueOrDefault((enchant.UpgradeId, level), BasisPoints);
            foreach (var modifier in NamedModifiers(enchant.AttributeType, enchant.AttributeValue, factor))
                yield return modifier;
        }
    }

    private IEnumerable<AttributeModifier> NamedModifiers(IReadOnlyList<string> names, IReadOnlyList<int> values, uint factor = BasisPoints)
    {
        if (names.Count != values.Count)
            throw new ResourceException("trial equipment", "attribute name/value lengths differ");
        return names.Select((name, index) => _assets.Inside.Modifier(name, decimal.Floor((decimal)values[index] * factor / BasisPoints)));
    }
}
