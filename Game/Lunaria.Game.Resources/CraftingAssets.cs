using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class CraftingAssets
{
    private readonly Dictionary<uint, PItemComposeRecipeTable> _recipes;
    private readonly Dictionary<uint, PItemComposeCostTable> _costs;
    private readonly Dictionary<uint, uint> _tokens;

    internal CraftingAssets(GameData data)
    {
        _recipes = data.PItemComposeRecipeTable.Values.ToDictionary(row => row.Id);
        _costs = data.PItemComposeCostTable.Values.ToDictionary(row => row.Id);

        _tokens = data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.UnlockComposeRecipe)
            .ToDictionary(row => row.Id,
                row => row.Param is [var target] ?
                    target :
                    throw new ResourceException("P_ItemTable.json", $"Recipe token {row.Id} requires one target"));

        if (_recipes.Count > (int)EnmSizeLimit.MaxRecipeLen || _recipes.Values.Any(row => !Enum.IsDefined(row.ItemComposeType)
                                                                                          || !data.Items.Exists(row.ResultItemId) ||
                                                                                          row.ComposeCostId.Count == 0
                                                                                          || row.ComposeCostId.Distinct().Count() !=
                                                                                          row.ComposeCostId.Count ||
                                                                                          row.ComposeCostId.Any(id => !_costs.ContainsKey(id)))
                                                            || _costs.Values.Any(row =>
                                                                row.CostItemCount == 0 || row.CostItemId.Count == 0 ||
                                                                row.CostItemId.Any(id => !data.Items.Exists(id)))
                                                            || _tokens.Values.Any(id => !_recipes.ContainsKey(id)))
            throw new ResourceException("Crafting catalogs", "Invalid recipes, costs or unlock tokens");
    }

    public IReadOnlyCollection<PItemComposeRecipeTable> Recipes => _recipes.Values;
    public PItemComposeRecipeTable? Recipe(uint id) => _recipes.GetValueOrDefault(id);
    public PItemComposeCostTable? Cost(uint id) => _costs.GetValueOrDefault(id);
    public uint? TokenRecipe(uint item) => _tokens.TryGetValue(item, out var id) ? id : null;
}
