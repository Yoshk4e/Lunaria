using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    internal void RecordProgress(IEnumerable<EventRequirement> rules, ulong count)
    {
        using var operationTime = BeginOperation();
        if (count == 0) return;

        RefreshTaskActivities();
        var taskContext = TaskActivityContext();
        var dailyChanged = false;

        foreach (var rule in rules.DistinctBy(rule => UnlockAssets.Key(rule.SubType, rule.Args)))
        {
            GlobalEvents.Record(rule.SubType, rule.Args, count);
            TaskActivities.Record(rule, count, taskContext);
            BigMonthCards.Record(rule, count, UtcNow, BigMonthCardFeature);
            dailyChanged |= DailyMissions.Record(rule.SubType, rule.Args, count);
        }
        if (dailyChanged) _changes.Add(new SCDailyMissionNtf { Data = DailyMissions.ToDailyMissionData() });
        RefreshGlobalUnlocks();
    }

    public DailyMissionData DailyMissionData()
    {
        using var operationTime = BeginOperation();
        var data = DailyMissions.ToDailyMissionData();
        RefreshGlobalUnlocks();
        return data;
    }

    public SCDailyMissionActivePointClaim ClaimDailyMissionPoints()
    {
        using var operationTime = BeginOperation();
        ResetDailyMissionsIfDue();
        var response = DailyMissions.ClaimActivePoints();
        RefreshGlobalUnlocks();
        return response;
    }

    /// <summary>A player who stays online over the day change has logged in on the new day too.</summary>
    internal void RecordDailyLogin()
    {
        if (DailyMissions.Record(GlobalEventSub.PlayerLogin, [], 1))
            _changes.Add(new SCDailyMissionNtf { Data = DailyMissions.ToDailyMissionData() });
    }

    private void ResetDailyMissionsIfDue()
    {
        if (DailyMissions.AdvanceTime(UtcNow))
            _changes.Add(new SCDailyMissionNtf { Data = DailyMissions.ToDailyMissionData() });
    }
}
