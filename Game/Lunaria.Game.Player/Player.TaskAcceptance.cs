using System.Globalization;
using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCTaskAcceptInfoRsp TaskAcceptanceData()
    {
        using var operationTime = BeginOperation();
        RefreshTaskAcceptance();
        return Tasks.AcceptanceData();
    }

    public SCTaskAcceptCondUpdateRsp ReportTaskAcceptanceCondition(uint id)
    {
        using var operationTime = BeginOperation();
        RefreshTaskAcceptance();
        var notifications = new List<IMessage>();
        var code = Tasks.ReportAcceptanceCondition(id, notifications);
        QueueAcceptanceChanges(notifications);
        if (code == 0) RefreshTaskAcceptance();
        return new SCTaskAcceptCondUpdateRsp { Result = code, CondId = id };
    }

    public SCTaskAcceptRsp AcceptTask(uint type, uint id)
    {
        using var operationTime = BeginOperation();
        RefreshTaskAcceptance(autoAccept: false);
        var notifications = new List<IMessage>();
        var code = Tasks.AcceptTask(type, id, notifications);
        QueueAcceptanceChanges(notifications);
        return new SCTaskAcceptRsp { Result = code, TaskType = type, TaskId = id };
    }

    private void RefreshTaskAcceptance(bool autoAccept = true) =>
        QueueAcceptanceChanges(Tasks.RefreshAcceptance(AcceptanceConditionMet, autoAccept));

    private void RefreshTaskAcceptance(List<TaskActionOutcome> outcomes)
    {
        var notifications = Tasks.RefreshAcceptance(AcceptanceConditionMet)
            .Where(notification => TasksBootstrapped || notification is not SCTaskProgressUpdateNtf).ToArray();

        if (outcomes.Count == 0)
            QueueAcceptanceChanges(notifications);
        else if (notifications.Length > 0)
        {
            // The client must see the completed prerequisite before the newly accepted task.
            var previous = outcomes[^1];
            outcomes[^1] = previous with { Notifications = previous.Notifications.Concat(notifications).ToArray() };
        }
    }

    private void QueueAcceptanceChanges(IEnumerable<IMessage> notifications)
    {
        // Before task bootstrap the task lists carry new tasks; acceptance updates still reach their own module.
        foreach (var notification in notifications)
            if (TasksBootstrapped || notification is not SCTaskProgressUpdateNtf)
                _changes.Add(notification);
    }

    private bool AcceptanceConditionMet(PTaskAcceptCond condition)
    {
        var args = condition.ConditionParams;

        return condition.ConditionType switch {
            TaskAcceptConditionType.PlayerTeamLevel => Progress.TeamLevel >= uint.Parse(args[0], CultureInfo.InvariantCulture),
            TaskAcceptConditionType.PlayerTaskFinish => Tasks.IsFinished(uint.Parse(args[0], CultureInfo.InvariantCulture),
                uint.Parse(args[1], CultureInfo.InvariantCulture)),
            TaskAcceptConditionType.UnlockCondition => IsGlobalConditionMet(uint.Parse(args[0], CultureInfo.InvariantCulture)),
            TaskAcceptConditionType.ServerTime => UtcNow >= assets.TaskAcceptance.Time(condition.Id),
            _ => false
        };
    }
}
