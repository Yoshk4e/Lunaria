using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

internal sealed record WantedRoomClearRule(EventRequirement Event, WantedModeType Mode, IReadOnlyList<ulong> RoomEvents)
{
    internal static WantedRoomClearRule Read(EventRequirement rule)
    {
        if (rule.Args is [var argument] && argument.Split(',', 2) is [var mode, var rooms]
            && uint.TryParse(UnlockAssets.Normalize(mode), NumberStyles.None, CultureInfo.InvariantCulture, out var modeId)
            && Enum.IsDefined((WantedModeType)modeId))
            return new(rule, (WantedModeType)modeId, UnlockAssets.NumericArgs([rooms]));

        throw new ResourceException("P_GlobalEventFinish_Unlock.json", $"invalid {rule.SubType} rule arguments: {string.Join(", ", rule.Args)}");
    }
}
