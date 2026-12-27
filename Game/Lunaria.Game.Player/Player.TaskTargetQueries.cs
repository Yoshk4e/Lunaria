using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Lunaria.Game.World;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool TryEvaluateQuestCondition(PTaskActionsTyped action, out uint? progress)
    {
        progress = null;
        var target = (ServerTarget)action.ServerTargetType;
        if (target == ServerTarget.OwnClue)
        {
            if (TargetParameter.TryIds(action.ServerParam1, out var clues))
                progress = (uint)clues.Count(clue => Cases.States.Values.Any(state => state.Clues.ContainsKey(clue)));
            return true;
        }
        var hasId = TargetParameter.TryId(action.ServerParam1, out var id);
        var hasArgument = TargetParameter.TryCount(action.ServerParam2, out var argument);
        var met = target switch {
            ServerTarget.CaseStageReached => hasId && id <= uint.MaxValue && hasArgument
                && assets.Cases.Stage(argument)?.CaseId == id && Cases.IsStageFinished(argument),
            ServerTarget.EnterMap => hasId && Map.Phase == MapPhase.Loaded && Map.MapId == id,
            ServerTarget.TaskAccepted => hasId && id <= uint.MaxValue
                && (Tasks.IsProcessing(hasArgument && argument != 0 ? argument : TaskAssets.QuestMain, (uint)id)
                    || Tasks.IsFinished(hasArgument && argument != 0 ? argument : TaskAssets.QuestMain, (uint)id)),
            ServerTarget.ReadLetter => hasId && id <= uint.MaxValue
                && Affinities.Letter((uint)id) is { ReadAt: > 0 },
            ServerTarget.CompleteLock => hasId && id <= uint.MaxValue && LockPicking.Save.CompletedLocks.Contains((uint)id),
            // The only objective of this kind passes 0: a layer of any Abyss, even one passed before the step.
            ServerTarget.CompleteAbyss => hasId && id <= uint.MaxValue && Abyss.Highest((uint)id) > 0,
            _ => false
        };
        if (met) progress = 1;
        return target is ServerTarget.OwnClue or ServerTarget.CaseStageReached or ServerTarget.EnterMap
            or ServerTarget.TaskAccepted or ServerTarget.ReadLetter or ServerTarget.CompleteLock
            or ServerTarget.CompleteAbyss;
    }
}
