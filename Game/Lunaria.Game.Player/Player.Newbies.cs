using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RefreshNewbies()
    {
        var previous = Newbies.Query();
        Newbies.Refresh((type, args) => GlobalEvents.Progress(type, args, CurrentGlobalProgress));
        NotifyNewbieChanges(previous);
    }

    private void NotifyNewbieChanges(SCNewbieGetDataResponse previous)
    {
        var current = Newbies.Query();

        var changed = new SCNewbieProgressUpdateNtf {
            Newbies = { current.Newbies.Where(row => !previous.Newbies.Contains(row)) },
            Stages = { current.Stages.Where(row => !previous.Stages.Contains(row)) }
        };
        if (changed.Newbies.Count > 0 || changed.Stages.Count > 0) _changes.Add(changed);
    }

    public SCNewbieGetDataResponse NewbieData()
    {
        using var operation = BeginOperation();
        RefreshNewbies();
        return Newbies.Query();
    }

    public SCNewbieClaimNewbieRewardResponse ClaimNewbieTask(uint id)
    {
        using var operation = BeginOperation();
        RefreshNewbies();
        var code = Newbies.CheckTaskClaim(id);
        if (code != 0) return new() { Result = code, NewbieId = id };

        var previous = Newbies.Query();
        Newbies.ClaimTask(id);
        var delivery = GrantRewards(assets.Newbies.TaskRewards(id), EnmItemReason.EnmItemChangeNewbieEventReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        NotifyNewbieChanges(previous);
        return new() { NewbieId = id };
    }

    public SCNewbieClaimStageRewardResponse ClaimNewbieStage(uint id)
    {
        using var operation = BeginOperation();
        RefreshNewbies();
        var code = Newbies.CheckStageClaim(id);
        if (code != 0) return new() { Result = code, StageId = id };

        var previous = Newbies.Query();
        Newbies.ClaimStage(id);
        var delivery = GrantRewards(assets.Newbies.StageRewards(id), EnmItemReason.EnmItemChangeNewbieStageReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        NotifyNewbieChanges(previous);
        RefreshGlobalUnlocks();
        return new() { StageId = id };
    }
}
