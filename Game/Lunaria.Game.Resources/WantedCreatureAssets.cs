using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WantedCreatureAssets(
    IEnumerable<PWPCreatureLevelTable> levels,
    IEnumerable<PWPCreatureFightAttrTable> attributes,
    AttributeColumns columns
)
{
    private readonly Dictionary<(uint Creature, uint Entry), uint> _levels =
        levels.ToDictionary(row => (row.SilverCreatureId, row.WantedPosterEntryId), row => row.Level);
    private readonly Dictionary<(uint Creature, uint Quality, uint Level), PWPCreatureFightAttrTable> _attributes =
        attributes.ToDictionary(row => (row.SilverCreatureId, row.Quality, row.Level));

    public IReadOnlyList<AttributeModifier> Attributes(uint creature, uint quality, uint entry)
    {
        if (!_levels.TryGetValue((creature, entry), out var level)
            || !_attributes.TryGetValue((creature, quality, level), out var row))
            throw new ResourceException("P_WPCreatureFightAttrTable.json",
                $"Missing Wanted creature {creature}, quality {quality}, entry {entry}.");

        return columns.Of(row);
    }
}
