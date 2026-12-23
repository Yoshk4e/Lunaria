using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WantedModifierAssets(IEnumerable<POutsideBuffTable> rows, AttributeColumns columns)
{
    private readonly Dictionary<uint, POutsideBuffTable> _buffs = rows.ToDictionary(row => row.Id);

    public IReadOnlyList<AttributeModifier> Of(uint id)
    {
        if (!_buffs.TryGetValue(id, out var row)) throw new ResourceException("P_OutsideBuffTable.json", $"Missing Wanted buff {id}.");

        var result = new List<AttributeModifier>();
        Add(row.TempAttributeType1, row.TempAttributeValue1);
        Add(row.TempAttributeType2, row.TempAttributeValue2);
        Add(row.TempAttributeType3, row.TempAttributeValue3);
        return result;

        void Add(string name, int value)
        {
            if (name.Length > 0) result.Add(columns.Parse(name, value));
        }
    }
}
