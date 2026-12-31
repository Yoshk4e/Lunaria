using System.Globalization;

namespace Lunaria.Game.Resources;

public class ConstantTable<TKey, TValue>(string table, IReadOnlyDictionary<TKey, TValue> values) where TKey : struct, Enum
{
    protected string Table { get; } = table;

    public TValue this[TKey key] => values.TryGetValue(key, out var value) ? value
        : throw new ResourceException(Table, $"missing constant {key}");
}

public sealed class ConstantTable<TKey>(string table, IReadOnlyDictionary<TKey, string> values)
    : ConstantTable<TKey, string>(table, values) where TKey : struct, Enum
{
    public TNumber Number<TNumber>(TKey key) where TNumber : IParsable<TNumber>
    {
        var value = this[key];
        return TNumber.TryParse(value, CultureInfo.InvariantCulture, out var number) ? number
            : throw new ResourceException(Table, $"constant {key} has invalid {typeof(TNumber).Name} value '{value}'");
    }
}
