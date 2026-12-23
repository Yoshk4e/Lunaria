using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record CraftingSave
{
    public IReadOnlyList<uint> UnlockedRecipes { get; init; } = [];
}

public sealed partial class CraftingManager(CraftingAssets assets) : TrackedObject
{
    private CraftingSave __tracked_state = new();
    [Tracked] private partial CraftingSave _state { get; set; }
    public CraftingSave Save => _state;

    public bool HasRecipe(uint id) => assets.Recipe(id) is {} recipe
                                      && (recipe.IsDefaultUnlock || _state.UnlockedRecipes.Contains(id));

    public IReadOnlyList<uint> Recipes => assets.Recipes.Where(row => HasRecipe(row.Id)).Select(row => row.Id).Order().ToArray();

    public int CheckUnlock(uint id) => assets.Recipe(id) is null ? (int)EnmTextCode.EnmTextComposeRecipeNotFound
        : HasRecipe(id) ? (int)EnmTextCode.EnmTextComposeRecipeAlreadyUnlocked
        : Recipes.Count >= (int)EnmSizeLimit.MaxRecipeLen ? (int)EnmTextCode.EnmTextComposeRecipeListFull : 0;

    public void Unlock(uint id) => _state = _state with { UnlockedRecipes = _state.UnlockedRecipes.Append(id).Order().ToArray() };

    public void Load(CraftingSave state)
    {
        if (state.UnlockedRecipes.Distinct().Count() != state.UnlockedRecipes.Count
            || state.UnlockedRecipes.Count > (int)EnmSizeLimit.MaxRecipeLen
            || state.UnlockedRecipes.Any(id => assets.Recipe(id) is null or { IsDefaultUnlock: true }))
            throw new InvalidDataException("Invalid saved crafting recipes");

        _state = state;
        AcceptLoadedState();
    }
}
