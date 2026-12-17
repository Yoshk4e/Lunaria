using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class InsideAttributeAssets
{
    private readonly Dictionary<string, int> _byEnum = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, bool> _permyriad = [];

    public InsideAttributeAssets(
        IReadOnlyDictionary<string, PInsideAttributeTable> rows,
        IReadOnlyDictionary<string, CBattleAttributeTable> battleAttributes)
    {
        foreach (var row in rows.Values)
        {
            _permyriad[(int)row.Id] = row.AllowPermyriad;
            _byEnum[row.AttrEnum] = (int)row.Id;
        }

        foreach (var row in battleAttributes.Values)
        {
            var name = Enum.GetName(row.AttrEnum)
                ?? throw new ResourceException("C_BattleAttributeTable.json", $"unknown attribute {row.AttrEnum}");
            _permyriad[(int)row.AttrEnum] = row.AllowPermyriad;
            _byEnum[name] = (int)row.AttrEnum;
        }

        Attr = new AttributeIds(
            RequireId("MAXHP"),
            RequireId("HP"),
            RequireId("ATK"),
            RequireId("DEF"),
            RequireId("ATK_CRITICALCHANCE"),
            RequireId("ATK_CRITICALDAMAGE"),
            RequireId("ATK_BODYPARTBREAK_ADD_RATE"),
            RequireId("SHIELD"),
            RequireId("PERMANENT_LIQUID"),
            RequireId("PERMANENT_LIQUID_MAX"));
    }

    public AttributeIds Attr { get; }

    public IEnumerable<(string Name, int Id)> Names => _byEnum.Select(pair => (pair.Key, pair.Value));

    public bool IsPermyriad(int id) => _permyriad.GetValueOrDefault(id);

    public int Id(string enumName) =>
        _byEnum.TryGetValue(enumName, out var id) ?
            id :
            throw new ResourceException("P_InsideAttributeTable.json", $"p_insideattributetable: missing attribute {enumName}");

    public AttributeModifier Modifier(string name, decimal value)
    {
        if (name.EndsWith("_Add", StringComparison.Ordinal))
            return new(Id(name[..^"_Add".Length]), 0, value, 0);
        if (name.EndsWith("_Multi", StringComparison.Ordinal))
            return new(Id(name[..^"_Multi".Length]), 0, 0, value);
        return new(Id(name), value, 0, 0);
    }

    private int RequireId(string name) => Id(name);

    /// <summary>GetValueForBattle divides flat stats by 10000 but uses permyriad rates directly.</summary>
    public int Scale(int attrId, int value) => IsPermyriad(attrId) ? value : value * 10_000;
}
