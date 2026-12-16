using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>
/// One attribute change from a Motive or a talent. <see cref="Add"/> is in table units (scaled for the wire like the
/// base stat) and <see cref="Multi"/> is a permyriad increase of that attribute.
/// </summary>
public readonly record struct AttributeModifier(int AttrId, int Add, int Multi);

/// <summary>
/// Motive bonuses included in the server's character attributes.
/// </summary>
public sealed class CharacterBonusAssets
{
    private readonly Dictionary<uint, AttributeModifier[]> _motiveRows = [];
    private readonly MotiveAssets _motives;

    public CharacterBonusAssets(
        IReadOnlyDictionary<string, PMotiveAttributeTable> motiveAttributes,
        AttributeColumns columns,
        MotiveAssets motives
    )
    {
        _motives = motives;

        // The client's own Motive calculation reads these columns the same way.
        foreach (var row in motiveAttributes.Values)
        {
            _motiveRows[row.Id] = columns.Of(row);
        }
    }

    /// <summary>The Motive's level row plus its breakthrough row, as the client's _CalcMotiveAttribute adds them.</summary>
    public IEnumerable<AttributeModifier> MotiveModifiers(uint motiveId, uint level, uint breakLevel) =>
        new[] { _motives.AddAttributeId(motiveId, level), _motives.BreakAddAttributeId(motiveId, breakLevel) }
            .Where(id => id != 0)
            .SelectMany(id => _motiveRows.GetValueOrDefault(id) ?? []);
}
