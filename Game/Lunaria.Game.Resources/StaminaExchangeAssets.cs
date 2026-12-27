using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class StaminaExchangeAssets
{
    private readonly Dictionary<uint, PStaminaExchangeTable> _exchanges;
    private readonly Dictionary<uint, PStaminaExchangeCostTable[]> _costGroups;

    internal StaminaExchangeAssets(GameData data)
    {
        _exchanges = data.PStaminaExchangeTable.Values.ToDictionary(row => row.Id);
        _costGroups = data.PStaminaExchangeCostTable.Values.GroupBy(row => row.GroupId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.ExchangeCount).ToArray());

        foreach (var (groupId, tiers) in _costGroups)
        {
            if (tiers[^1].ExchangeCount != 1 || tiers.Select(row => row.ExchangeCount).Distinct().Count() != tiers.Length)
                throw new ResourceException("P_StaminaExchangeCostTable.json", $"Invalid price tiers for group {groupId}");
        }

        foreach (var row in _exchanges.Values)
        {
            if (row.StaminaType is not (StaminaType.Common or StaminaType.IntelCenter)
                || row.ExchangeCount is 0 or > int.MaxValue
                || data.Items.CurrencyItemFor((int)row.MoneyType) is null
                || !_costGroups.ContainsKey(row.CostGroupId)
                || !data.Limits.GroupExists(row.LimitGroupId))
            {
                throw new ResourceException("P_StaminaExchangeTable.json", $"Invalid stamina exchange {row.Id}");
            }
        }
    }

    public PStaminaExchangeTable? Exchange(uint id) => _exchanges.GetValueOrDefault(id);

    public uint Price(PStaminaExchangeTable exchange, ulong order) =>
        _costGroups[exchange.CostGroupId].First(row => row.ExchangeCount <= order).CostCount;
}
