using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCBalatroEndRsp SettleBalatro(CSBalatroEndReq request)
    {
        using var operation = BeginOperation();
        var code = Balatro.CheckSettlement(request);
        if (code != 0) return new() { Result = code };

        IntelRiskData();
        var cost = checked((ulong)request.RepeatedClaimCount * assets.Balatro.ReplayRiskCost);
        code = IntelRisk.CheckSpend(cost);
        if (code != 0) return new() { Result = code };

        var run = Balatro.Run!;
        var won = Balatro.IsWin;
        var state = Balatro.Save;
        var first = Balatro.FirstClear ? assets.Balatro.FirstRewards(run.LevelId) : [];

        var repeated = assets.Balatro.ReplayRewards.Select(item => item with { Count = checked(item.Count * request.RepeatedClaimCount) })
            .Where(item => item.Count > 0).ToArray();
        var passExperience = Balatro.RewardRound?.BattlePassExpNum ?? 0;
        RefreshBalatroRunProgress();
        Balatro.Settle();

        if (cost > 0)
        {
            IntelRisk.Spend(checked((uint)cost));
            _changes.Add(IntelRiskNotification());

            RecordProgress(
                assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCost).Concat(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCostTotal)),
                cost);
        }
        var delivery = GrantRewards(first.Concat(repeated), EnmItemReason.EnmItemChangeBalatro);
        foreach (var message in delivery.Presentation) _changes.Add(message);

        if (passExperience > 0 && BattlePasses.AddExp(assets.Balatro.BattlePassId, passExperience).Changed)
            Gameplay.Publish(new BattlePassChanged(assets.Balatro.BattlePassId));
        RecordBalatroSettlement(run, request, state, won);
        RefreshGlobalUnlocks();

        return new() {
            FirstPassRewards = { first.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) },
            RepeatedRewards = { repeated.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        };
    }
}
