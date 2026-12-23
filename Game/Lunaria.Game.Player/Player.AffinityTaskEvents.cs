using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private uint? EvaluateLetterTarget(PTaskActionsTyped action)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var letter)
            || !TargetParameter.TryCount(action.ServerParam2, out var option)) return null;

        return Affinities.Letter(letter) is { ReplyAt: > 0 } state && (option == 0 || state.OptionId == option) ? 1u : null;
    }

    private void RegisterAffinityDateTask(uint type, uint task)
    {
        if (type != TaskAssets.QuestMain) return;

        foreach (var date in assets.Affinity.Dates.Where(row => row.DateTaskId.Contains(task)))
        {
            if (Characters.All.FirstOrDefault(row => row.CharacterId == date.CharacterId) is not {} character) continue;

            var social = Affinities.Get(character.InstId).Social;

            Affinities.SetSocial(character.InstId,
                social with { AcceptedDates = social.AcceptedDates.Append(date.Id).Distinct().Order().ToArray() });
        }
    }

    internal void OnAffinityTaskProgress(TaskProgressResult progress)
    {
        if (!progress.Recorded) return;

        if (progress.TaskCompleted && progress.TaskType == TaskAssets.QuestMain)
        {
            RefreshAffinityDay();

            foreach (var character in Characters.All.Where(row => assets.Affinity.CharacterTask(row.CharacterId) == progress.TaskId))
                RecordAffinityMemory(character.InstId, AffinityEventType.CharacterTask, progress.TaskId);
        }
        RefreshLetters();
    }
}
