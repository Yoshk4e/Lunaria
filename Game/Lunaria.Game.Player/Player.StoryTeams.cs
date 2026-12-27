using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private enum StoryTeamState { Unmanaged, Pending, Active, Expired }

    private StoryTeamState StoryTeamStateOf(ulong source, ulong extension)
    {
        if (assets.TmpTeams.WorldObject(source, extension) is not {} scope)
            return StoryTeamState.Unmanaged;
        if (Tasks.IsFinished(scope.TaskType, scope.TaskId))
            return StoryTeamState.Expired;
        if (!Tasks.Processing.TryGetValue((scope.TaskType, scope.TaskId), out var task) || !task.IsActivated)
            return StoryTeamState.Pending;
        if (!TaskManager.MatchesMap(scope.MapId, Map.MapId))
            return StoryTeamState.Expired;

        // Step IDs are not chronological; use their position in the task's configured graph.
        var current = assets.Tasks.StepIndex(scope.TaskType, scope.TaskId, task.CurrentStep.StepId);
        var start = assets.Tasks.StepIndex(scope.TaskType, scope.TaskId, scope.StepIdStart);
        var end = assets.Tasks.StepIndex(scope.TaskType, scope.TaskId, scope.StepIdEnd);
        if (current < 0 || start < 0 || end < start)
            return StoryTeamState.Unmanaged;
        // Client-only actions can run before the next saved checkpoint, but cannot cross an unfinished server gate.
        return current < start && !Tasks.CanReachStep(scope.TaskType, scope.TaskId, scope.StepIdStart) ? StoryTeamState.Pending
            : current > end ? StoryTeamState.Expired : StoryTeamState.Active;
    }

    private bool ExpireStoryTeam(bool notify)
    {
        if (ActiveTemporaryTeam is not { Type: EnmTmpTeamType.World or EnmTmpTeamType.Map } active
            || active.MapId == Map.MapId && (active.Type != EnmTmpTeamType.World
                || StoryTeamStateOf(active.Source, active.SourceExt) is not (StoryTeamState.Pending or StoryTeamState.Expired)))
            return false;

        SaveActiveSelection(active);
        ActiveTemporaryTeam = null;
        CaptureBattleTeamChange();
        // Announce the team of the new map directly. The client drops a team change that arrives while it still assembles
        // the previous one, so naming the owned party first left it in place.
        if (active.MapId != Map.MapId && Battles.Current is null)
            ActivateInitialMapTeam();
        // PddTempTeam requests the restored party after its UI-state transition; an unsolicited update bypasses that wait.
        if (notify && Battles.Current is null)
            _changes.Add(new SCCharacterCurTeamRsp { Result = 0, CurTeam = CurrentTeamData() });
        return true;
    }

    private bool CanChangeStoryTeamDuringBattle(EnmTmpTeamType type, TeamSrc source) =>
        type == EnmTmpTeamType.World && ActiveTemporaryTeam is null or { Type: EnmTmpTeamType.World }
            && StoryTeamStateOf(source.Src, source.SrcExt) == StoryTeamState.Active
        || type == EnmTmpTeamType.None && CanClearStoryTeam();

    private bool CanClearStoryTeam()
    {
        if (ActiveTemporaryTeam is null) return true;
        return ActiveTemporaryTeam is { Type: EnmTmpTeamType.World } active
            && assets.TmpTeams.WorldObject(active.Source, active.SourceExt) is { RemoveByLa: not 0 } scope
            && Tasks.CanReachStep(scope.TaskType, scope.TaskId, scope.StepIdEnd);
    }

    private bool IsSupersededStorySource(TeamSrc source)
    {
        if (ActiveTemporaryTeam is not { Type: EnmTmpTeamType.World } active
            || assets.TmpTeams.WorldObject(active.Source, active.SourceExt) is not {} current
            || assets.TmpTeams.WorldObject(source.Src, source.SrcExt) is not {} requested
            || current.TaskType != requested.TaskType || current.TaskId != requested.TaskId)
            return false;

        // Adjacent scopes overlap on the transition step; queued callbacks must not reverse the handoff.
        return assets.Tasks.StepIndex(current.TaskType, current.TaskId, current.StepIdStart)
            > assets.Tasks.StepIndex(requested.TaskType, requested.TaskId, requested.StepIdStart);
    }

    private void CaptureBattleTeamChange()
    {
        if (Battles.Current is not {} battle)
            return;
        var members = CurrentTeamMembers().ToArray();
        _battleParticipants.UnionWith(members);
        if (battle.Started)
            _battleTrustMembers = _battleTrustMembers.Union(members).ToArray();
    }
}
