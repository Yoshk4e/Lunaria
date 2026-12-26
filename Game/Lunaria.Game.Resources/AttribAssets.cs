using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

/// <summary>
/// The client merges fixed attributes in OutsideAttributeData.lua. Sending them here would double their values.
/// </summary>
public sealed partial class AttribAssets
{
    private const uint AttributeScale = 10_000;
    private readonly Dictionary<uint, PDevelopAttributeTable> _develop = [];
    private readonly Dictionary<uint, AttributeModifier[]> _developStats = [];
    private readonly Dictionary<uint, CFixedAttributeTable> _fixed = [];
    private readonly Dictionary<uint, AttributeModifier[]> _fixedStats = [];
    private readonly InsideAttributeAssets _inside;
    private readonly (int Id, int Value)[] _outsideDefaults;

    public AttribAssets(
        IReadOnlyDictionary<string, PDevelopAttributeTable> develop,
        IReadOnlyDictionary<string, CFixedAttributeTable> fixedTable,
        IReadOnlyDictionary<string, POutsideAttributeTable> outside,
        InsideAttributeAssets inside,
        AttributeColumns columns
    )
    {
        foreach (var row in develop.Values)
        {
            _develop[row.Id] = row;
            _developStats[row.Id] = columns.Of(row);
        }

        foreach (var row in fixedTable.Values)
        {
            _fixed[row.Id] = row;
            _fixedStats[row.Id] = columns.Of(row);
        }

        _outsideDefaults = outside.Values
            .Where(r => r.Default != 0)
            .OrderBy(r => r.Id)
            .Select(r => (r.AttrEnum, r.Default))
            .ToArray();

        _inside = inside;
    }

    public IReadOnlyList<(int Id, int Value)> OutsideDefaults => _outsideDefaults;

    private PDevelopAttributeTable DevelopRow(CharacterAttributeProfile profile) =>
        _develop.GetValueOrDefault(profile.DevelopAttributeId)
        ?? throw new ResourceException("P_DevelopAttributeTable.json", $"missing attribute group {profile.DevelopAttributeId}");

    /// <summary>Multiply flat stats by 10000 for the wire. Permyriad rates are already scaled.</summary>
    private int Scale(int attrId, int value) => _inside.Scale(attrId, value);

    public int MaxHp(CharacterAttributeProfile profile) =>
        Totals(profile, _inside.Attr.Maxhp).Value / Scale(_inside.Attr.Maxhp, 1);

    public AttributeTotals Totals(CharacterAttributeProfile profile, int attribute) =>
        Stats(DevelopRow(profile), profile.Level).GetValueOrDefault(attribute);

    public int PermanentLiquidMax(uint characterId) =>
        (int)(_fixed.GetValueOrDefault(characterId)?.PermanentLiquidMax
              ?? throw new ResourceException("C_FixedAttributeTable.json", $"missing fixed attribute group {characterId}"));

    /// <summary>
    /// Base attributes use the character's attribute group and the level/break multipliers.
    /// </summary>
    public IReadOnlyDictionary<int, AttributeTotals> ForCharacter(
        CharacterAttributeProfile profile,
        int? currentHp = null,
        int? currentPermanentLiquid = null,
        int? maxHpCeiling = null
    )
    {
        var output = Stats(DevelopRow(profile), profile.Level);
        var attr = _inside.Attr;
        var maxHp = maxHpCeiling ?? output.GetValueOrDefault(attr.Maxhp).Value / Scale(attr.Maxhp, 1);
        var permanentLiquidMax = PermanentLiquidMax(profile.FixedAttributeId);
        var hp = Math.Clamp(currentHp ?? maxHp, min: 0, maxHp);
        var permanentLiquid = Math.Clamp(currentPermanentLiquid ?? permanentLiquidMax, min: 0, permanentLiquidMax);
        output[attr.Hp] = AttributeTotals.FromBase(Scale(attr.Hp, hp));
        output[attr.PermanentLiquid] = AttributeTotals.FromBase(Scale(attr.PermanentLiquid, permanentLiquid));
        output[attr.PermanentLiquidMax] = AttributeTotals.FromBase(Scale(attr.PermanentLiquidMax, permanentLiquidMax));

        // The client fills a fixed attribute only when the server omits it, so a generic default would hide it.
        var fixedStats = _fixedStats[profile.FixedAttributeId].ToLookup(row => row.AttrId);

        foreach (var (id, value) in _outsideDefaults)
            output.TryAdd(id, fixedStats.Contains(id)
                ? AttributeTotals.Sum(fixedStats[id], Scale(id, 1))
                : AttributeTotals.FromBase(Scale(id, value)));
        return output;
    }

    private Dictionary<int, AttributeTotals> Stats(PDevelopAttributeTable row, PLevelUpTemplateTable level)
    {
        var modifiers = _developStats[row.Id].AsEnumerable();

        return modifiers.GroupBy(m => m.AttrId).ToDictionary(group => group.Key, group => {
            var multiplier = group.Key == _inside.Attr.Maxhp ? level.ScaleMaxhp
                : group.Key == _inside.Attr.Atk ? level.ScaleAtk
                : group.Key == _inside.Attr.Def ? level.ScaleDef : AttributeScale;
            var totals = AttributeTotals.Sum(group, Scale(group.Key, 1));

            return new AttributeTotals(totals.Base * multiplier / AttributeScale,
                totals.Add * multiplier / AttributeScale, totals.Multi * multiplier / AttributeScale);
        });
    }
}
