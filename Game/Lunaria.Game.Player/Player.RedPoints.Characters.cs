using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private static readonly ServerRedPoint[] ConstellationRedPoints = [
        ServerRedPoint.Constellation1, ServerRedPoint.Constellation2, ServerRedPoint.Constellation3,
        ServerRedPoint.Constellation4, ServerRedPoint.Constellation5, ServerRedPoint.Constellation6
    ];

    private void RefreshCharacterRedPoints()
    {
        RedPoints.SyncDynamic(ServerRedPoint.CharacterNew, Characters.All.Select(character => character.InstId));
        RedPoints.SyncDynamic(ServerRedPoint.CharacterBreak, Characters.All
            .Where(character => CanAffordCharacterBreak(character.InstId)).Select(character => character.InstId));
        var gemCost = assets.Progression.MaxGemCost(Progress.EarnedWorldLevel);
        RedPoints.SyncStatic(ServerRedPoint.GemCostIncrease,
            gemCost > assets.Progression.MaxGemCost(1) && IsSystemUnlocked((uint)SystemFunction.GemUI) ? [gemCost] : []);

        var candidates = Characters.All.Where(character =>
            Bag.CountOf(assets.Constellations.CostItem(character.CharacterId)) > 0).ToArray();
        for (var index = 0; index < ConstellationRedPoints.Length; index++)
        {
            var point = (uint)index + 1;
            RedPoints.SyncDynamic(ConstellationRedPoints[index], candidates
                .Where(character => Skills.CheckConstellation(character.InstId, point, Characters) == 0)
                .Select(character => character.InstId));
        }
    }

    private bool CanAffordCharacterBreak(ulong character)
    {
        if (Characters.CheckBreak(character, Progress.WorldLevel) != 0 || Characters.NextBreak(character) is not { } step)
            return false;

        return Bag.CanAfford(step.CostItems) && Wallet.CanAfford(Wallet.CoinMoneyType, step.CostCurrency);
    }
}
