using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class HouseTimedOutputAssets
{
    private const string TableFile = "P_HouseGlobalEffectTable.json";
    private enum OutputTier : uint { Initial = 0, Level20 = 20, Level40 = 40, Level60 = 60, Level80 = 80 }
    private readonly record struct OutputKey(uint Character, string Category, OutputTier Tier);
    private readonly Dictionary<OutputKey, IReadOnlyList<HouseTimedOutput>> _outputs;

    public HouseTimedOutputAssets(IEnumerable<PHouseGlobalEffectTable> rows, ItemAssets items)
    {
        var outputs = new Dictionary<OutputKey, List<HouseTimedOutput>>();
        var intervals = new HashSet<uint>();
        foreach (var row in rows)
        {
            if (row.EffectTargetType != HouseEffectTarget.TimedItemOutput || row.EffectType != HouseEffectCondition.BuildingCategory)
                throw new ResourceException(TableFile, $"unsupported effect {row.Id}");

            foreach (var (tier, values) in Tiers(row))
            {
                var output = Parse(row.Id, values);
                intervals.Add(output.IntervalSeconds);
                if (!items.Exists(output.ItemId) || output.IntervalSeconds == 0
                                                || output.Cost > 0 && !items.IsMoneyType(output.MoneyType))
                    throw new ResourceException(TableFile, $"invalid timed output {row.Id}");

                foreach (var category in row.Condition.Distinct())
                {
                    var key = new OutputKey(row.CharaId, category, tier);
                    if (!outputs.TryGetValue(key, out var list))
                    {
                        list = [];
                        outputs.Add(key, list);
                    }
                    list.Add(output);
                }
            }
        }

        // Settlement batches complete cycles in chronological order. Native effects share one period.
        if (intervals.Count != 1) throw new ResourceException(TableFile, "timed outputs must share a settlement period");
        _outputs = outputs.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<HouseTimedOutput>)pair.Value.AsReadOnly());
    }

    public IReadOnlyList<HouseTimedOutput> For(PHouseTable house, uint character, uint level) => house.HouseType == HouseType.Intel ?
        _outputs.GetValueOrDefault(new OutputKey(character, house.IntelBuildType.ToString(), TierFor(level))) ?? [] : [];

    private static OutputTier TierFor(uint level) => level switch {
        >= (uint)OutputTier.Level80 => OutputTier.Level80,
        >= (uint)OutputTier.Level60 => OutputTier.Level60,
        >= (uint)OutputTier.Level40 => OutputTier.Level40,
        >= (uint)OutputTier.Level20 => OutputTier.Level20,
        _ => OutputTier.Initial
    };

    private static IEnumerable<(OutputTier Tier, IReadOnlyList<string> Values)> Tiers(PHouseGlobalEffectTable row)
    {
        yield return (OutputTier.Initial, row.EffectValue1);
        yield return (OutputTier.Level20, row.EffectValue2);
        yield return (OutputTier.Level40, row.EffectValue3);
        yield return (OutputTier.Level60, row.EffectValue4);
        yield return (OutputTier.Level80, row.EffectValue5);
    }

    private static HouseTimedOutput Parse(uint id, IReadOnlyList<string> values)
    {
        if (values.Count != 5) throw new ResourceException(TableFile, $"effect {id} needs five output parameters");
        return new(id, uint.Parse(values[0]), uint.Parse(values[1]), int.Parse(values[2]), uint.Parse(values[3]), uint.Parse(values[4]));
    }
}
