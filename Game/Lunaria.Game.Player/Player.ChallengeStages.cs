using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private int ChallengeStageAccess(uint id) => assets.ChallengeStages.Config(id) is null ?
        (int)EnmTextCode.EnmTextActivityIdInvalid :
        Activities.AccessCode(id, ActivityContext());

    public SCChallengeStageDataRsp ChallengeStageData(uint id)
    {
        using var operation = BeginOperation();
        var code = ChallengeStageAccess(id);
        return code == 0 ? ChallengeStages.Query(id) : new() { Result = code, ActivityId = id };
    }

    public SCChallengeStageStartLevelRsp StartChallengeStage(uint activity, uint level)
    {
        using var operation = BeginOperation();
        var code = ChallengeStageAccess(activity);

        if (code == 0 && (Battles.Current is not null || InWantedRun || Abyss.Active is not null || Dungeons.Current is not null))
            code = (int)EnmTextCode.EnmTextBattleStateNotMatch;
        if (code == 0) code = ChallengeStages.Start(activity, level, UtcNow);
        return new() { Result = code, ActivityId = activity, LevelId = level };
    }

    public SCChallengeStageFinishLevelRsp FinishChallengeStage(uint activity, uint level, uint score)
    {
        using var operation = BeginOperation();
        var code = ChallengeStageAccess(activity);
        if (code != 0) return new() { Result = code, ActivityId = activity, LevelId = level };

        var response = ChallengeStages.Finish(activity, level, score);

        if (response.Result == 0 && response.IndexStar.Count > 0)
            RecordProgress(assets.Unlocks.ArgEvents(GlobalEventSub.ChallengeStageCount, level)
                .Concat(assets.Unlocks.CountEvents(GlobalEventSub.ChallengeStageCount)), 1);
        return response;
    }

    public SCChallengeStageRewardRsp ClaimChallengeStageRewards(uint activity)
    {
        using var operation = BeginOperation();
        var code = ChallengeStageAccess(activity);
        if (code != 0) return new() { Result = code, ActivityId = activity };

        var claims = ChallengeStages.Claimable(activity);
        if (claims.Count == 0) return new() { Result = (int)EnmTextCode.EnmTextTaskActivityNoClaimableTask, ActivityId = activity };

        ChallengeStages.Claim(claims);
        var delivery = GrantRewards(claims.SelectMany(assets.ChallengeStages.Reward), EnmItemReason.EnmItemChangeChallengeStageActivity);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        return new() { ActivityId = activity, RewardIds = { claims } };
    }
}
