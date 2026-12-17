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

    public PBAttribDataElem ToProto(int id) => new() {
        AttribType = id, TotalBase = Clamp(Base), TotalAdd = Clamp(Add), TotalMulti = Clamp(Multi)
    };

    public static AttributeTotals Sum(IEnumerable<AttributeModifier> modifiers, int unit) => new(
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Base) * unit),
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Add) * unit),
        (long)decimal.Floor(modifiers.Sum(modifier => modifier.Multi)));

    private static int Clamp(long value) => (int)Math.Clamp(value, int.MinValue, int.MaxValue);
}
