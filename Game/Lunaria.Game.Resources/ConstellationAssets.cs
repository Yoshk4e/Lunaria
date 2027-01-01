using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class ConstellationAssets
{
    private readonly Dictionary<(uint Character, uint Point), PConstellationTable> _points;
    private readonly Dictionary<uint, PConstellationTable[]> _pointsByCharacter;
    private readonly Dictionary<uint, uint> _maxLevels;
    private readonly Dictionary<uint, uint> _costItems;
    private readonly InsideAttributeAssets _inside;

    public ConstellationAssets(IReadOnlyDictionary<string, PConstellationTable> points,
        IReadOnlyDictionary<string, PCharacterTable> characters, InsideAttributeAssets inside)
    {
        _points = points.Values.ToDictionary(row => (row.CharacterId, row.Point));
        _pointsByCharacter = _points.Values.GroupBy(row => row.CharacterId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        _maxLevels = _pointsByCharacter.ToDictionary(pair => pair.Key, pair => pair.Value.Max(row => row.Point));
        _costItems = characters.Values.ToDictionary(row => row.Id, row => row.AwakenItemId);
        _inside = inside;
    }

    public bool Exists(uint character, uint point) => _points.ContainsKey((character, point));
    public uint CostItem(uint character) => _costItems[character];
    public uint MaxLevel(uint character) => _maxLevels.GetValueOrDefault(character);

    public IEnumerable<AttributeModifier> Modifiers(uint character, uint level) =>
        (_pointsByCharacter.GetValueOrDefault(character) ?? []).Where(row => row.Point <= level)
            .SelectMany(row => AttributeList(row));

    private IEnumerable<AttributeModifier> AttributeList(PConstellationTable point)
    {
        if (point.AttributeType.Count != point.AttributeValue.Count)
            throw new ResourceException("P_ConstellationTable.json", $"attribute lengths differ at {point.Id}");
        return point.AttributeType.Select((name, index) => _inside.Modifier(name, point.AttributeValue[index]));
    }
}
