namespace Lunaria.Game.Resources.Tables;

public enum ItemComposeType
{
    MaterialsFixed = 1,
    MaterialsSelect,
    Consumables,
    Equipment
}

[GameTable("P_ItemComposeRecipeTable.json", Root = "P_ItemComposeRecipeTable")]
public sealed record PItemComposeRecipeTable : TableRow
{
    public uint Id { get; init; }
    public ItemComposeType ItemComposeType { get; init; }
    public List<uint> ComposeCostId { get; init; } = [];
    public uint MoneyCostCount { get; init; }
    public uint ResultItemId { get; init; }
    public uint LimitGroupId { get; init; }
    public bool IsDefaultUnlock { get; init; }
}

[GameTable("P_ItemComposeCostTable.json", Root = "P_ItemComposeCostTable")]
public sealed record PItemComposeCostTable : TableRow
{
    public uint Id { get; init; }
    public List<uint> CostItemId { get; init; } = [];
    public uint CostItemCount { get; init; }
}

[GameTable("P_DuctInstanceObject.json", Root = "P_DuctInstanceObject")]
public sealed record PDuctInstanceObject : TableRow
{
    public ulong Id { get; init; }
    public ulong SubRegionId { get; init; }
    public uint TaskCompletion { get; init; }
    public uint SecurityLevel { get; init; }
    public uint CostId { get; init; }
    public uint CostCount { get; init; }
}
