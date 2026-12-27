using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private ulong CoffeeUnlockProgress(CoffeeUnlockRow row) =>
        row.NeedCount == 0 ? 0 : GlobalEvents.Progress(row.SubType, row.Args, CurrentGlobalProgress);

    private bool CoffeeUnlocked(CoffeeUnlockRow row) => CoffeeUnlockProgress(row) >= row.NeedCount;

    public SCResCoffeeStageInfo CoffeeData()
    {
        using var operation = BeginOperation();

        return new() {
            Stages = {
                assets.Coffee.Stages.OrderBy(row => row.Id).Select(row => {
                    var progress = Coffee.Progress(row.Id);
                    var current = CoffeeUnlockProgress(row);

                    return new CoffeeStageInfo {
                        StageId = row.Id, BestScore = progress.BestScore, IndexStar = { progress.Stars.Select(star => (uint)star) },
                        Status = (uint)(progress.Cleared ? CoffeeStageStatus.Cleared :
                            current >= row.NeedCount ? CoffeeStageStatus.Unlocked : CoffeeStageStatus.Locked),
                        Progress = current, NeedCount = row.NeedCount
                    };
                })
            }
        };
    }

    public SCResCoffeeGetActiveStage ActiveCoffeeStage()
    {
        using var operation = BeginOperation();

        return new() {
            StageId = Coffee.Save.ActiveStage,
            UnlockIngreIds = { assets.Coffee.Ingredients.Where(CoffeeUnlocked).Select(row => row.Id) },
            UnlockAddInsIds = { assets.Coffee.AddIns.Where(CoffeeUnlocked).Select(row => row.Id) }
        };
    }

    public SCResCoffeeStartStage StartCoffee(uint stage)
    {
        using var operation = BeginOperation();
        if (assets.Coffee.Stage(stage) is not {} row) return new() { Result = (int)EnmTextCode.EnmTextParamNotValid, StageId = stage };
        if (!CoffeeUnlocked(row)) return new() { Result = (int)EnmTextCode.EnmTextParamNotValid, StageId = stage };

        Coffee.Start(stage);
        return new() { StageId = stage };
    }

    public SCResCoffeeFinishStage FinishCoffee(CSReqCoffeeFinishStage request)
    {
        using var operation = BeginOperation();

        var reply = new SCResCoffeeFinishStage
            { Result = Coffee.CheckFinish(request.StageId, request.TotalScore, request.IndexStar), StageId = request.StageId };
        if (reply.Result != 0) return reply;

        reply.IsNewBest = request.TotalScore > Coffee.Progress(request.StageId).BestScore;
        var added = Coffee.Finish(request.StageId, request.TotalScore, request.IndexStar);
        if (Coffee.Save.ReplayStage == request.StageId)
        {
            RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.CoffeeFinishLevel)
                .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.CoffeeFinishLevel, request.StageId)), 1);
        }

        var rewards = assets.Coffee.Rank(request.StageId, added);
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeCoffeeStageReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        reply.TotalScore = request.TotalScore;
        reply.IndexStar.Add(request.IndexStar);
        reply.RankRewards.Add(rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        RefreshGlobalUnlocks();
        return reply;
    }

    public SCResCoffeeClaimReward ClaimCoffeeReplay(uint stage, uint times)
    {
        using var operation = BeginOperation();
        var reply = new SCResCoffeeClaimReward { Result = Coffee.CheckReplay(stage, times) };
        if (reply.Result != 0) return reply;

        IntelRiskData();
        var cost = (ulong)assets.Coffee.Stage(stage)!.ReplayRiskCost * times;
        reply.Result = IntelRisk.CheckSpend(cost);
        if (reply.Result != 0) return reply;

        var rewards = assets.Coffee.Replay(stage, times);
        IntelRisk.Spend(checked((uint)cost));
        Coffee.ConsumeReplay();
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeCoffeeReplayReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        _changes.Add(IntelRiskNotification());
        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCostTotal), checked((uint)cost));
        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCost), checked((uint)cost));
        reply.Rewards.Add(rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        return reply;
    }
}
