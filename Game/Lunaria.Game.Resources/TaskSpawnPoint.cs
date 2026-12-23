using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record TaskSpawnPoint(ulong MapId, int X, int Y, int Z, int Pitch, int Yaw, int Roll)
{
    public uint TaskType { get; init; }
    public ulong ActionId { get; init; }
    public static TaskSpawnPoint Parse(PTaskActionsTyped action)
    {
        if (!ulong.TryParse(action.ServerParam1, NumberStyles.None, CultureInfo.InvariantCulture, out var map) || map == 0)
            throw new ResourceException("P_TaskActions", $"Invalid spawn map for action {action.Id}");
        var position = FVectorText.Parse(action.ServerParam2, "P_TaskActions.server_param2");
        var rotation = FVectorText.Parse(action.ServerParam3, "P_TaskActions.server_param3");
        return new(map, position.X, position.Y, position.Z, rotation.X, rotation.Y, rotation.Z) {
            TaskType = action.TaskType, ActionId = action.Id
        };
    }
}
