using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RefreshInteriorTasks()
    {
        var changed = InteriorTasks.Refresh((type, args) => GlobalEvents.Progress(type, args, CurrentGlobalProgress));
        if (changed.Count > 0) _changes.Add(new SCHouseInteriorTaskUpdateNtf { ChangedTaskList = { changed } });
    }

    public SCHouseInteriorTaskInfoRsp InteriorTaskData()
    {
        using var operation = BeginOperation();
        RefreshInteriorTasks();
        return InteriorTasks.Query();
    }

    public SCHouseInteriorTaskClaimRsp ClaimInteriorTasks(uint task)
    {
        using var operation = BeginOperation();
        RefreshInteriorTasks();
        if (!IsSystemUnlocked((uint)SystemFunction.HomesteadHandbookUI)) return new() { Result = (int)EnmTextCode.EnmTextNotUnlock };

        var code = InteriorTasks.CheckTaskClaim(task);
        if (code != 0) return new() { Result = code };

        var ids = InteriorTasks.ClaimTasks();
        var delivery = GrantRewards(ids.SelectMany(assets.InteriorTasks.TaskRewards), EnmItemReason.EnmItemChangeHouseInteriorTaskReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        var tasks = ids.Select(InteriorTasks.TaskData).ToArray();

        _changes.Add(new SCHouseInteriorTaskUpdateNtf {
            ChangedTaskList = { tasks },
            ChangedChapterList = { ids.Select(id => assets.InteriorTasks.Task(id)!.ChapterId).Distinct().Select(InteriorTasks.ChapterData) }
        });
        return new() { TaskList = { tasks } };
    }

    public SCHouseInteriorChapterClaimRsp ClaimInteriorChapter(uint chapter, uint threshold)
    {
        using var operation = BeginOperation();
        if (!IsSystemUnlocked((uint)SystemFunction.HomesteadHandbookUI)) return new() { Result = (int)EnmTextCode.EnmTextNotUnlock };

        var code = InteriorTasks.CheckChapterClaim(chapter, threshold);
        if (code != 0) return new() { Result = code };

        InteriorTasks.ClaimChapter(chapter);
        var delivery = GrantRewards(assets.InteriorTasks.ChapterRewards(chapter), EnmItemReason.EnmItemChangeHouseInteriorChapterReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        var data = InteriorTasks.ChapterData(chapter);
        _changes.Add(new SCHouseInteriorTaskUpdateNtf { ChangedChapterList = { data } });
        return new() { ChapterData = data };
    }
}
