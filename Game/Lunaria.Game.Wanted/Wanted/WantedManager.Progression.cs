using Lunaria.Game.Resources;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    public void RecordPassExperience(uint passId, uint amount)
    {
        if (_run is not {} run || amount == 0) return;

        if (run.Rewards.PassId != 0 && run.Rewards.PassId != passId)
            throw new InvalidOperationException("A Wanted run cannot award multiple rebate passes.");

        run.Rewards = run.Rewards with { PassId = passId, Experience = checked(run.Rewards.Experience + amount) };
    }

    private bool MainRouteCleared(RunState run)
    {
        var mainSteps = Enumerable.Range(1, checked((int)run.MaxStep))
            .Where(step => assets.Wanted.StepsOf(run.RouteId, (uint)step)
                .Any(process => process.StepType == (uint)WantedStepType.Common));
        var lastMain = (uint)mainSteps.Max();

        return run.Step > lastMain || run.Step == lastMain && run.Current.EventDone
                                                           && run.Current.Awards.All(award => award.Chosen);
    }
}
