using Msg;

namespace Lunaria.Game.Resources;

public readonly record struct AttributeTotals(long Base, long Add, long Multi)
{
    private const int MultiplierScale = 10_000;

    public int Value => Clamp(Base + (long)decimal.Floor((decimal)Base * Multi / MultiplierScale + Add));

    public AttributeTotals WithBase(long value) => this with { Base = Base + value };

    public static AttributeTotals FromBase(long value) => new(value, 0, 0);

    public static AttributeTotals operator +(AttributeTotals left, AttributeTotals right) =>
        new(left.Base + right.Base, left.Add + right.Add, left.Multi + right.Multi);

    public static AttributeTotals operator -(AttributeTotals left, AttributeTotals right) =>
        new(left.Base - right.Base, left.Add - right.Add, left.Multi - right.Multi);

    public PBAttribDetailSourceElem ToDetail(OutsideAttributeSource source) => new() {
        AttribSource = (int)source, TotalBase = Clamp(Base), TotalAdd = Clamp(Add), TotalMulti = Clamp(Multi)
    };

    public PBAttribDataElem ToProto(int id) => new() {
        AttribType = id, TotalBase = Clamp(Base), TotalAdd = Clamp(Add), TotalMulti = Clamp(Multi)
    };

    public static AttributeTotals Sum(IEnumerable<AttributeModifier> modifiers, int unit) => new(
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Base) * unit),
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Add) * unit),
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Multi)));

    public static IReadOnlyList<SourcedAttributeTotals> SplitSources(IEnumerable<SourcedAttributeModifier> modifiers, int unit)
    {
        var groups = modifiers.GroupBy(row => row.Source).OrderBy(group => group.Key).ToArray();
        var bases = Allocate(groups.Select(group => group.Sum(row => row.Modifier.Base) * unit).ToArray());
        var additions = Allocate(groups.Select(group => group.Sum(row => row.Modifier.Add) * unit).ToArray());
        var multipliers = Allocate(groups.Select(group => group.Sum(row => row.Modifier.Multi)).ToArray());

        return groups.Select((group, index) => new SourcedAttributeTotals(group.Key, new(bases[index], additions[index], multipliers[index])))
            .ToArray();
    }

    private static long[] Allocate(decimal[] values)
    {
        var rounded = values.Select(value => (long)decimal.Floor(value)).ToArray();
        var remainder = checked((int)((long)decimal.Floor(values.Sum()) - rounded.Sum()));

        // Allocate sub-unit rounding by largest remainder so sources still sum to the ordinary reply.
        foreach (var index in Enumerable.Range(0, values.Length).OrderByDescending(index => values[index] - rounded[index])
                     .ThenBy(index => index).Take(remainder))
            rounded[index]++;
        return rounded;
    }

    private static int Clamp(long value) => (int)Math.Clamp(value, int.MinValue, int.MaxValue);
}
