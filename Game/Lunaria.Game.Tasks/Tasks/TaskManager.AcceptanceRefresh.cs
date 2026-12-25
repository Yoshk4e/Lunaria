using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed partial class TaskManager
{
    public IReadOnlyList<IMessage> RefreshAcceptance(Func<PTaskAcceptCond, bool> conditionMet, bool autoAccept = true)
    {
        var notifications = new List<IMessage>();
        if (autoAccept) notifications.AddRange(StartPrerequisiteTasks());

        foreach (var rule in assets.TaskAcceptance.All)
        {
            var key = (rule.TaskType, rule.TaskId);
            var previous = _acceptance.GetValueOrDefault(key);

            if (IsProcessing(rule.TaskType, rule.TaskId) || IsFinished(rule.TaskType, rule.TaskId))
            {
                if (previous is not null)
                {
                    _acceptance.Remove(key);
                    notifications.Add(AcceptanceRemoved(rule.TaskType, rule.TaskId));
                }
                continue;
            }

            if (previous is null && rule.UnlockConditionId != 0 && !conditionMet(assets.TaskAcceptance.Condition(rule.UnlockConditionId)!))
                continue;

            if (previous is null && _acceptance.Count >= (int)EnmSizeLimit.MaxTaskAcceptUnlockedTasksLen)
                throw new InvalidOperationException("Pending task acceptance capacity exhausted");

            var finished = rule.AcceptConditionIdList.Where(id => {
                var remembered = previous?.FinishedConditions.Contains(id) == true;
                if (assets.TaskAcceptance.ClientReport(id)) return remembered;

                return remembered && !assets.TaskAcceptance.NeedReset(id) || conditionMet(assets.TaskAcceptance.Condition(id)!);
            }).Order().ToArray();

            if (previous is null || !previous.FinishedConditions.SequenceEqual(finished))
                _acceptance[key] = new(rule.TaskType, rule.TaskId, finished);

            if (autoAccept && AcceptanceReady(_acceptance[key]) && _processing.Count < MaxProcessing)
            {
                var code = AcceptTask(rule.TaskType, rule.TaskId, notifications);
                if (code != 0) throw new InvalidOperationException($"Ready task {rule.TaskType}/{rule.TaskId} could not be accepted: {code}");
            } else if (previous is null || !previous.FinishedConditions.SequenceEqual(finished))
            {
                notifications.Add(new SCTaskAcceptInfoNtf {
                    Type = previous is null ? ETaskAcceptInfoNtfType.Unlock : ETaskAcceptInfoNtfType.CondUpdate,
                    TaskAcceptInfos = { AcceptanceInfo(_acceptance[key]) }
                });
            }
        }
        return notifications;
    }
}
