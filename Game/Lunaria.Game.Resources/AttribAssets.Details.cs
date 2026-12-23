using Msg;

namespace Lunaria.Game.Resources;

public sealed partial class AttribAssets
{
    public IReadOnlyList<PBAttribDetailDataElem> Details(
        CharacterAttributeProfile profile,
        CharacterAttributeProfile unbroken,
        PBCharacterAttribData brief,
        IEnumerable<SourcedAttributeModifier> modifiers
    )
    {
        var sources = new Dictionary<int, Dictionary<OutsideAttributeSource, AttributeTotals>>();

        void Add(int id, OutsideAttributeSource source, AttributeTotals value)
        {
            if (value == default) return;

            if (!sources.TryGetValue(id, out var values)) sources[id] = values = [];
            values[source] = values.GetValueOrDefault(source) + value;
        }

        var developed = Stats(DevelopRow(profile), profile.Level);
        var withoutBreak = Stats(DevelopRow(unbroken), unbroken.Level);

        foreach (var value in developed)
        {
            Add(value.Key, OutsideAttributeSource.Level, withoutBreak.GetValueOrDefault(value.Key));
            Add(value.Key, OutsideAttributeSource.Break, value.Value - withoutBreak.GetValueOrDefault(value.Key));
        }
        var bonuses = modifiers.ToArray();

        foreach (var group in bonuses.GroupBy(row => row.Modifier.AttrId))
        foreach (var source in AttributeTotals.SplitSources(group, Scale(group.Key, 1)))
            Add(group.Key, source.Source, source.Totals);

        foreach (var row in brief.AttribData)
        {
            var total = new AttributeTotals(row.TotalBase, row.TotalAdd, row.TotalMulti);

            var assigned =
                sources.GetValueOrDefault(row.AttribType)?.Values.Aggregate(default(AttributeTotals), (sum, value) => sum + value) ?? default;
            Add(row.AttribType, OutsideAttributeSource.Init, total - assigned);
        }
        var present = brief.AttribData.Select(row => row.AttribType).ToHashSet();

        foreach (var group in _fixedStats[profile.FixedAttributeId].GroupBy(row => row.AttrId).Where(group => !present.Contains(group.Key)))
            Add(group.Key, OutsideAttributeSource.Init, AttributeTotals.Sum(group, Scale(group.Key, 1)));

        return sources.OrderBy(pair => pair.Key).Select(pair => new PBAttribDetailDataElem {
            AttribType = pair.Key, Sources = { pair.Value.OrderBy(source => source.Key).Select(source => source.Value.ToDetail(source.Key)) }
        }).ToArray();
    }
}
