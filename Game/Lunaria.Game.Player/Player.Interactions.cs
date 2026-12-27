using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool InteractionContextMatches(InteractionKind kind, ulong id)
    {
        var instance = assets.Interactions.Instance(kind, id);

        return instance is not null && (instance.MapId == 0 || assets.Maps.Map(instance.MapId)?.WorldId == assets.Maps.Map(Map.MapId)?.WorldId)
                                    && (instance.TaskId == 0 || Tasks.Processing.ContainsKey((instance.TaskType, instance.TaskId))
                                                             || Tasks.Finished.Any(task =>
                                                                 task.Type == instance.TaskType && task.Id == instance.TaskId));
    }

    public SCInteractStateUpdateRSP UpdateInteraction(InteractStateData? data)
    {
        using var operation = BeginOperation();
        if (data is null) return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var kind = (InteractionKind)data.Type;

        var code = InteractionContextMatches(kind, data.InstId) ?
            Interactions.Update(new(kind, data.InstId, data.State)) :
            (int)EnmTextCode.EnmTextInvalidArgs;
        return new() { Result = code, InteractState = code == 0 ? data.Clone() : null };
    }

    public SCInteractStateDelRSP DeleteInteraction(uint type, ulong id)
    {
        using var operation = BeginOperation();
        var kind = (InteractionKind)type;

        return new() {
            Type = type, InstId = id,
            Result = InteractionContextMatches(kind, id) ? Interactions.Delete(kind, id) : (int)EnmTextCode.EnmTextInvalidArgs
        };
    }
}
