using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCComposeGetRecipes CraftingRecipes() => new() { RecipeIds = { Crafting.Recipes } };

    private int CheckRecipeToken(uint item) => assets.Crafting.TokenRecipe(item) is {} recipe ?
        Crafting.CheckUnlock(recipe) :
        (int)EnmTextCode.EnmTextComposeRecipeNotFound;

    private void UnlockRecipeToken(uint item)
    {
        var recipe = assets.Crafting.TokenRecipe(item)!.Value;
        Crafting.Unlock(recipe);
        _changes.Add(new SCComposeRecipeUnlockNtf { RecipeId = recipe });
    }

    public SCComposeExecute Compose(CSComposeExecute request)
    {
        using var operation = BeginOperation();
        ExpireInventory(UtcNow);
        var reply = new SCComposeExecute { RecipeId = request.RecipeId, ComposeTimes = request.ComposeTimes };

        if (assets.Crafting.Recipe(request.RecipeId) is not {} recipe)
            reply.Result = (int)EnmTextCode.EnmTextComposeRecipeNotFound;
        else if (!Crafting.HasRecipe(recipe.Id)) reply.Result = (int)EnmTextCode.EnmTextComposeRecipeNotUnlocked;
        else
        {
            var plan = PlanCraftingCosts(request);
            reply.Result = plan.Code;
            if (reply.Result == 0 && !Bag.CanAfford(plan.Items)) reply.Result = (int)EnmTextCode.EnmTextComposeItemNotEnough;

            if (reply.Result == 0 && plan.Prices.Any(price => !Wallet.CanAfford(price.MoneyType, price.Amount)))
                reply.Result = (int)EnmTextCode.EnmTextComposeMoneyNotEnough;

            if (reply.Result == 0 && recipe.LimitGroupId != 0 && !assets.Limits.GroupExists(recipe.LimitGroupId))
                reply.Result = (int)EnmTextCode.EnmTextDataNotLoad;

            if (reply.Result == 0)
            {
                reply.Result = Purchase(plan.Items, plan.Prices, () => Limits.Consume(recipe.LimitGroupId, request.ComposeTimes, UtcNow),
                    EnmItemReason.EnmItemChangeCompose);

                if (reply.Result == (int)EnmTextCode.EnmTextCountGroupLimit)
                    reply.Result = (int)EnmTextCode.EnmTextComposeLimitGroupNotEnough;

                if (reply.Result == 0)
                {
                    var delivery = GrantRewards([new(recipe.ResultItemId, request.ComposeTimes)], EnmItemReason.EnmItemChangeCompose);
                    foreach (var message in delivery.Presentation) _changes.Add(message);
                    reply.ConsumeGroups.Add(request.ConsumeGroups.Select(group => group.Clone()));
                    reply.ProducedItems.Add(new ItemIdCount { ItemId = recipe.ResultItemId, Count = request.ComposeTimes });

                    RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.Compose)
                        .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.Compose, recipe.ResultItemId)).Distinct(), request.ComposeTimes);
                    RefreshGlobalUnlocks();
                }
            }
        }
        return reply;
    }
}
