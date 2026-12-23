using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class ItemEconomyAssets
{
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _decomposition;
    private readonly Dictionary<(uint Source, uint Destination), ItemExchangeRow> _exchanges;
    public uint MaxDecomposeEntries { get; }

    internal ItemEconomyAssets(GameData data)
    {
        MaxDecomposeEntries = checked((uint)decimal.Parse(data.PDecomposeConstTable.Values
            .Single(row => row.Key == DecomposeConstant.MaxDecomposeCount).Value, CultureInfo.InvariantCulture));

        _decomposition = data.PDecomposeItemTable.Values.ToDictionary(row => row.Id,
            row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id, row.Items).Select(item => item with {
                ItemId = data.Items.Exists(item.ItemId) ?
                    item.ItemId :
                    data.Items.CurrencyItemFor(checked((int)item.ItemId))
                    ?? throw new ResourceException("Item decomposition", $"Unknown reward {item.ItemId}")
            }).ToArray());

        var recipes = data.PExchangeTable.Values.OrderByDescending(row => row.Priority).ThenBy(row => row.Id).Cast<ItemExchangeRow>()
            .Concat(data.PExchangeChargeTable.Values.OrderBy(row => row.Id)).ToArray();
        _exchanges = recipes.GroupBy(row => (row.NeedItemId, row.DestItemId)).ToDictionary(group => group.Key, group => group.First());

        if (MaxDecomposeEntries == 0 || _decomposition.Any(pair => !data.Items.Exists(pair.Key) || pair.Value.Count == 0)
                                     || recipes.Any(row =>
                                         row.NeedItemCount == 0 || row.DestItemCount == 0 || !data.Items.Exists(row.NeedItemId) ||
                                         !data.Items.Exists(row.DestItemId)))
            throw new ResourceException("Item economy", "Invalid native decomposition or exchange recipe");
    }

    public IReadOnlyList<ItemGrant>? Decomposition(uint item) => _decomposition.GetValueOrDefault(item);
    public ItemExchangeRow? Exchange(uint source, uint destination) => _exchanges.GetValueOrDefault((source, destination));

    public static bool AddAmount(IDictionary<uint, uint> amounts, uint item, ulong count)
    {
        var previous = amounts.TryGetValue(item, out var stored) ? stored : 0;
        if (count > uint.MaxValue - previous) return false;

        amounts[item] = previous + (uint)count;
        return true;
    }
}
