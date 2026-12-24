using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public int CheckTeleport(ulong id, Vector3Int? location)
    {
        if (id != 0 || location is null)
            return Map.CheckTeleport(id, location);

        var destinations = Tasks.PendingClientActions(ClientTaskTarget.TransmitToSubLevel)
            .Select(action => ulong.TryParse(action.ClientParam1, out var map) ? map : 0)
            .Where(map => assets.Maps.SpawnPos(map) is {} position
                && position == (location.X, location.Y, location.Z))
            .Distinct().ToArray();

        return destinations.Length switch {
            0 => Map.CheckTeleport(id, location),
            1 => Map.CheckSubLevelTeleport(destinations[0], location),
            _ => (int)EnmTextCode.EnmTextMapCondition
        };
    }
}
