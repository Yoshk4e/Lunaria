using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool NewspaperMessageAvailable(PNewspaperMessage row)
    {
        if (row.TaskFinish.Count == 0 && row.TaskStepFinish.Count == 0) return true;

        for (var index = 0; index < row.TaskFinish.Count; index += 2)
            if (Tasks.Finished.Any(task => task.Type == row.TaskFinish[index] && task.Id == row.TaskFinish[index + 1]))
                return true;

        for (var index = 0; index < row.TaskStepFinish.Count; index += 3)
        {
            var type = checked((uint)row.TaskStepFinish[index]);
            var id = checked((uint)row.TaskStepFinish[index + 1]);
            var step = row.TaskStepFinish[index + 2];
            if (Tasks.IsFinished(type, id) || Tasks.HasPassedStep(type, id, step)) return true;
        }
        return false;
    }

    private void RefreshNewspaperMessages()
    {
        foreach (var id in Newspapers.Add(assets.Newspapers.Messages.Where(NewspaperMessageAvailable).Select(row => row.Id)))
            _changes.Add(new SCNewspaperMessageAddNtf { MessageId = id });
    }

    public SCNewspaperAllRsp NewspaperData()
    {
        using var operation = BeginOperation();
        RefreshNewspaperMessages();
        return Newspapers.Query(UtcNow);
    }

    public SCNewspaperPublishRsp PublishNewspaper(CSNewspaperPublishReq request)
    {
        using var operation = BeginOperation();
        RefreshNewspaperMessages();
        var code = Newspapers.CheckPublish(request.MessageIds, request.FeedbackConfigIds, UtcNow);
        if (code != 0) return new() { Result = code };

        var issue = Newspapers.Publish(request.MessageIds, request.FeedbackConfigIds, UtcNow);
        var delivery = GrantRewards(assets.Newspapers.Reward, EnmItemReason.EnmItemChangeNewspaper);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        return new() { Issue = issue };
    }
}
