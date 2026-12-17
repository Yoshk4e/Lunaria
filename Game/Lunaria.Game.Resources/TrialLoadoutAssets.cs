using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class TrialLoadoutAssets
{
    private const uint BasisPoints = 10_000;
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
        InitializeEquipment();
    }

    public IEnumerable<AttributeModifier> Modifiers(uint character, PTmpTrainingGroupTable training, uint ownedConstellation)
    {
        var constellation = training.ConstellationType switch {
            TmpCharacterConstellationType.Config => training.Constellation,
            TmpCharacterConstellationType.Mapping => ownedConstellation,
            _ => throw new ResourceException("P_TmpTrainingGroupTable.json", $"unknown constellation mode at {training.Id}")
        };
        return TalentModifiers(character, training.TalentDataId)
            .Concat(MotiveModifiers(training.MotiveDataId))
            .Concat(EquipmentModifiers(training))
            .Concat(_assets.Constellations.Modifiers(character, constellation));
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

    private static T Require<T>(IReadOnlyDictionary<uint, T> rows, uint id, string table) where T : class =>
        rows.TryGetValue(id, out var row) ? row : throw new ResourceException(table, $"missing row {id}");
}
