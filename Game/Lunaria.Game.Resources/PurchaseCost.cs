namespace Lunaria.Game.Resources;

public sealed record PurchaseCost(
    IReadOnlyList<ItemGrant> Items,
    IReadOnlyList<(int MoneyType, long Amount)> Prices
);
