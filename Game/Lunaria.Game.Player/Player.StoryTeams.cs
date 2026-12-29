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

    /// <summary>The team of a quest follows the player through the districts of its level; the team of a map does not.</summary>
    private bool LeftMapOf(ActiveTemporaryTeam team) => team.MapId != Map.MapId
        && (team.Type != EnmTmpTeamType.World || !assets.Maps.ShareLevel(team.MapId, Map.MapId));

    private bool ExpireStoryTeam(bool notify)
    {
        if (ActiveTemporaryTeam is not { Type: EnmTmpTeamType.World or EnmTmpTeamType.Map } active
            || !LeftMapOf(active) && (active.Type != EnmTmpTeamType.World
                || StoryTeamStateOf(active.Source, active.SourceExt) is not (StoryTeamState.Pending or StoryTeamState.Expired)))
            return false;

        SaveActiveSelection(active);
        ActiveTemporaryTeam = null;
        CaptureBattleTeamChange();
        // Announce the team of the new map directly. The client drops a team change that arrives while it still assembles
        // the previous one, so naming the owned party first left it in place.
        if (LeftMapOf(active) && Battles.Current is null)
            ActivateInitialMapTeam();
        // PddTempTeam requests the restored party after its UI-state transition; an unsolicited update bypasses that wait.
        if (notify && Battles.Current is null)
        {
            _changes.Add(new SCCharacterCurTeamRsp { Result = 0, CurTeam = CurrentTeamData() });
            ReleaseExpiredTrials();
        }
        return true;
    }

    /// <summary>
    /// Takes back the trial characters whose story segment or dungeon is over. Call this only once the client has been
    /// given its restored party: it drops all data of a removed character, including one still on the field.
    /// </summary>
    public void ReleaseExpiredTrials(bool notify = true)
    {
        // Battle reports and settlement still refer to the characters that took part.
        if (Battles.Current is not null)
            return;

        var expired = _temporarySelections.Where(entry => TrialsExpired(entry.Value)).ToArray();
        if (expired.Length == 0)
            return;

        foreach (var (key, _) in expired)
            _temporarySelections.Remove(key);

        var kept = KnownTrials().Select(trial => trial.InstanceId).ToHashSet();
        var released = expired.SelectMany(entry => entry.Value.Trials).Select(trial => trial.InstanceId)
            .Where(id => !kept.Contains(id)).Distinct().ToArray();
        if (notify && released.Length > 0)
            _changes.Add(new SCTmpCharacterDelNtf { List = { released } });
    }

    private bool TrialsExpired(TemporaryTeamSelection selection) => selection.Trials.Count > 0
        && !IsSelectionOf(ActiveTemporaryTeam, selection) && !IsSelectionOf(SuspendedStoryTeam, selection)
        && selection.Type switch {
            EnmTmpTeamType.World => StoryTeamStateOf(selection.Source, selection.SourceExt) == StoryTeamState.Expired,
            EnmTmpTeamType.Map => selection.Source != Map.MapId,
            EnmTmpTeamType.Dungeon => Dungeons.Current is not {} dungeon || DungeonTeamSource(dungeon.DungeonId) != selection.Source,
            _ => false
        };

    private static bool IsSelectionOf(ActiveTemporaryTeam? team, TemporaryTeamSelection selection) =>
        team is not null && team.Type == selection.Type && team.Source == selection.Source && team.SourceExt == selection.SourceExt;

    private bool CanChangeStoryTeamDuringBattle(EnmTmpTeamType type, TeamSrc source) =>
        type == EnmTmpTeamType.World && ActiveTemporaryTeam is null or { Type: EnmTmpTeamType.World }
            && StoryTeamStateOf(source.Src, source.SrcExt) == StoryTeamState.Active
        || type == EnmTmpTeamType.Map && CanChangeMapTeam(source)
        || type == EnmTmpTeamType.None && CanClearStoryTeam();

    /// <summary>
    /// A quest step can swap the team of its map while the battle runs (P_MapTeamTable StepTmpTeam). The client may ask
    /// ahead of the saved step, but not across an unfinished server gate.
    /// </summary>
    private bool CanChangeMapTeam(TeamSrc source)
    {
        if (ActiveTemporaryTeam is not { Type: EnmTmpTeamType.Map } || source.Src != Map.MapId
            || assets.TmpTeams.MapTaskType(source.Src) is not {} type)
            return false;

        var taskId = assets.Tasks.TaskOfStep(type, source.SrcExt);
        return Tasks.Processing.TryGetValue((type, taskId), out var task) && task.IsActivated
            && (assets.Tasks.StepIndex(type, taskId, source.SrcExt) <= assets.Tasks.StepIndex(type, taskId, task.CurrentStep.StepId)
                || Tasks.CanReachStep(type, taskId, source.SrcExt));
    }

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
