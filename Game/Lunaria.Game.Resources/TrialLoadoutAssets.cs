using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class TrialLoadoutAssets
{
    private readonly GameData _assets;
    private readonly Dictionary<uint, PTmpTalentTable[]> _talents;
    private readonly Dictionary<uint, PTmpMotiveTable> _motives;
    private readonly Dictionary<uint, PTmpMainEquipmentTable> _mainLoadouts;
    private readonly Dictionary<uint, PTmpSubEquipmentTable> _subLoadouts;

    public TrialLoadoutAssets(GameData assets)
    {
        _assets = assets;

        _talents = assets.PTmpTalentTable.Values.GroupBy(row => row.DataId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        _motives = assets.PTmpMotiveTable.Values.ToDictionary(row => row.Id);
        _mainLoadouts = assets.PTmpMainEquipmentTable.Values.ToDictionary(row => row.Id);
        _subLoadouts = assets.PTmpSubEquipmentTable.Values.ToDictionary(row => row.Id);
    }

    public IEnumerable<AttributeModifier> Modifiers(uint character, PTmpTrainingGroupTable training, uint ownedConstellation) =>
        SourcedModifiers(character, training, ownedConstellation).Select(row => row.Modifier);

    public IEnumerable<SourcedAttributeModifier> SourcedModifiers(uint character, PTmpTrainingGroupTable training, uint ownedConstellation)
    {
        var constellation = training.ConstellationType switch {
            TmpCharacterConstellationType.Config => training.Constellation,
            TmpCharacterConstellationType.Mapping => ownedConstellation,
            _ => throw new ResourceException("P_TmpTrainingGroupTable.json", $"unknown constellation mode at {training.Id}")
        };

        return TalentModifiers(character, training.TalentDataId)
            .Select(row => new SourcedAttributeModifier(OutsideAttributeSource.Talent, row))
            .Concat(MotiveModifiers(training.MotiveDataId).Select(row => new SourcedAttributeModifier(OutsideAttributeSource.Motive, row)))
            .Concat(_assets.Equipment.Modifiers(EquipmentLoadouts(training))
                .Select(row => new SourcedAttributeModifier(OutsideAttributeSource.Equipment, row)))
            .Concat(_assets.Constellations.Modifiers(character, constellation)
                .Select(row => new SourcedAttributeModifier(OutsideAttributeSource.Constellation, row)));
    }

    private IEnumerable<AttributeModifier> TalentModifiers(uint character, uint id)
    {
        if (id == 0)
            return [];

        var nodes = Require(_talents, id, "P_TmpTalentTable.json")
            .Where(row => row.Level > 0).Select(row => row.NodeId).Distinct();
        return _assets.Talents.Modifiers(character, nodes);
    }

    private IEnumerable<AttributeModifier> MotiveModifiers(uint id)
    {
        if (id == 0)
            return [];

        var row = Require(_motives, id, "P_TmpMotiveTable.json");
        return _assets.Motives.Modifiers(row.MotiveId, row.Level, _assets.Motives.BreakLevelFor(row.Level), row.Refine);
    }

    private IEnumerable<EquipmentLoadout> EquipmentLoadouts(PTmpTrainingGroupTable training)
    {
        if (training.MainEquipmentDataId != 0)
        {
            var main = Require(_mainLoadouts, training.MainEquipmentDataId, "P_TmpMainEquipmentTable.json");

            yield return new(main.EquipmentId, main.RefineLevel,
                main.EnchantId.Select((id, index) => new EquipmentEnchant(id, main.EnchantLevel.ElementAtOrDefault(index))).ToArray());
        }

        foreach (var id in new[] { training.SubEquipmentId1, training.SubEquipmentId2, training.SubEquipmentId3, training.SubEquipmentId4 }
                     .Where(id => id != 0))
        {
            var sub = Require(_subLoadouts, id, "P_TmpSubEquipmentTable.json");
            yield return new(sub.EquipmentId, sub.RefineLevel, []);
        }
    }

    private static T Require<T>(IReadOnlyDictionary<uint, T> rows, uint id, string table) where T : class =>
        rows.TryGetValue(id, out var row) ? row : throw new ResourceException(table, $"missing row {id}");
}
