namespace Lunaria.Game.Resources.Tables;

[GameTable("P_StaminaExchangeTable.json", Root = "P_StaminaExchangeTable")]
public sealed record PStaminaExchangeTable : TableRow
{
    public uint Id { get; init; }
    public StaminaType StaminaType { get; init; }
    public uint ExchangeCount { get; init; }
    public MoneyType MoneyType { get; init; }
    public uint CostGroupId { get; init; }
    public uint LimitGroupId { get; init; }
}

[GameTable("P_StaminaExchangeCostTable.json", Root = "P_StaminaExchangeCostTable")]
public sealed record PStaminaExchangeCostTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint ExchangeCount { get; init; }
    public uint CostCount { get; init; }
}
