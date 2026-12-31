using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    /// <summary>
    /// The client cannot resume a dungeon fought on the open world: it only sends CS_DUNGEONS_ENTER and
    /// CS_DUNGEONS_FINISH (s_CSM_WDG_ZombieWaveGameplaySystem, s_CSM_WDG_WorldRepeatableDungeonsGameplaySystem).
    /// Such a run saved in progress would refuse every later battle and dungeon entry, so it ends at login.
    /// </summary>
    internal void DropOpenWorldRunOnLogin()
    {
        if (Dungeons.Current is not { } current
            || Assets.Dungeons.Dungeon(current.DungeonId) is not { } dungeon || Assets.Maps.IsScriptedWorld(dungeon.MapId))
            return;

        Log.Flag("open world dungeon {DungeonId} left in progress, dropped at login", current.DungeonId);
        Dungeons.AbandonCurrent();
    }

    /// <summary>Return to the open world when the saved dungeon map has no run to resume.</summary>
    internal void LeaveStrandedDungeonMap()
    {
        if (Dungeons.Current is not null || InAbyss || !Assets.Maps.IsScriptedWorld(Map.MapId) || !Assets.Dungeons.IsDungeonMap(Map.MapId))
            return;

        ReturnToOpenWorld("dungeon");
    }

    /// <summary>
    /// A wanted poster map cannot be loaded at login: the big-world NPC system config it relies on is only loaded by
    /// the open world, so the NPC monster wait never ends (loading stuck at 96%). The client handles a run left
    /// from outside (SCWantedOutsideData current_id / current_step, RequestOutsideWPSettlement), so the role goes
    /// back to the open world and keeps its run.
    /// </summary>
    internal void LeaveWantedMapOnLogin()
    {
        if (!Assets.Maps.IsWantedPosterMap(Map.MapId))
            return;

        ReturnToOpenWorld("wanted poster");

        // A run kept outside its map has no active team until it is entered again: the client disables team
        // editing (Partners) while a temporary team is active, and the entry request edits the wanted selection.
        if (!Assets.Maps.IsWantedPosterMap(Map.MapId))
            Wanted.Suspend(true);
    }

    /// <summary>
    /// The client cannot log in to a house interior: its SubModuleList_HomeDecoration lists GameSettingCenter twice,
    /// so on the first map after login the wait for the settings is registered twice, never ends, and loading stays
    /// at 90%. Entering from the open world works, so the role goes back to the door.
    /// </summary>
    internal void LeaveHouseInteriorOnLogin()
    {
        if (Assets.Maps.IsHouseInteriorMap(Map.MapId))
            ReturnToOpenWorld("house interior");
    }

    /// <summary>The wanted run was left in progress and the role is outside its map.</summary>
    internal bool WantedSuspended => Wanted.Suspended;

    /// <summary>A wanted run is in progress on its map. A suspended run does not hold the open world.</summary>
    internal bool InWantedRun => Wanted.IsRunning && !WantedSuspended;

    private void ReturnToOpenWorld(string left)
    {
        if (Map.ReturnPoint is { } origin)
        {
            var position = origin.IsSynced ? (origin.X, origin.Y, origin.Z) : Assets.Maps.SpawnPos(origin.MapId);

            if (position is { } resume && Map.RestoreReturnPosition(origin.MapId, resume))
            {
                Log.Flag("left {Left} map at login, back to map {MapId}", left, origin.MapId);
                return;
            }
        }

        if (Assets.Maps.Savepoint(Map.Savepoint) is { } savepoint && Assets.Maps.SavepointPos(Map.Savepoint) is { } at
                                                                 && Map.RestoreReturnPosition(savepoint.MapId, at))
            Log.Flag("left {Left} map at login, back to savepoint {Savepoint}", left, Map.Savepoint);
    }

    /// <summary>Restore a completed story visit whose parent is waiting at its return boundary.</summary>
    internal void RestoreCompletedStoryReturn()
    {
        if (!assets.Maps.IsScriptedWorld(Map.MapId)) return;
        foreach (var state in Tasks.Processing.Values)
        {
            if (!state.IsActivated) continue;
            if (!state.IsActivated) continue;
            var steps = assets.Tasks.Steps(state.Type, state.TaskId);
            var index = assets.Tasks.StepIndex(state.Type, state.TaskId, state.CurrentStep.StepId);
            var boundary = steps.Skip(Math.Max(0, index - 1)).Take(index > 0 ? 2 : 1);
            foreach (var action in boundary.SelectMany(step => assets.Tasks.Actions(state.Type, step))
                         .Select(id => assets.Tasks.Action(state.Type, id)!))
            {
                if (StoryReturnPoint(action) is not { } point) continue;
                if (Map.RestoreReturnPosition(point.MapId, (point.X, point.Y, point.Z)))
                {
                    Map.RestoreQuestFacing(point);
                    return;
                }
            }
        }
    }

    private TaskSpawnPoint? StoryReturnPoint(PTaskActionsTyped dependency)
    {
        if (dependency.ServerTargetType != (int)ServerTarget.CompleteTask
            || !TargetParameter.TryCount(dependency.ServerParam1, out var task)) return null;
        var type = TargetParameter.TryCount(dependency.ServerParam2, out var configured) && configured != 0
            ? configured : TaskAssets.QuestMain;
        if (!Tasks.IsFinished(type, task)) return null;
        var actions = assets.Tasks.Steps(type, task).SelectMany(step => assets.Tasks.Actions(type, step))
            .Select(id => assets.Tasks.Action(type, id)!).ToArray();
        if (!actions.Any(action => action.ServerTargetType == (int)ServerTarget.ArriveMap
                && TargetParameter.TryId(action.ServerParam1, out var entered) && entered == Map.MapId)) return null;
        var exit = actions.LastOrDefault(action => action.ServerTargetType == (int)ServerTarget.PrepareMapSpawn);
        if (exit is null) return null;
        var point = TaskSpawnPoint.Parse(exit);
        return assets.Maps.IsPlayable(point.MapId) && !assets.Maps.IsScriptedWorld(point.MapId) ? point : null;
    }
}
