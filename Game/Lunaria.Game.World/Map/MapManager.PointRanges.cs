using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;

namespace Lunaria.Game.World;

public enum PointRangeReport
{
    OutsideRange,
    AlreadyReported,
    Accepted
}

public sealed partial class MapManager
{
    [Untracked] private uint? _locationSyncWorld;
    [Untracked] private readonly HashSet<uint> _reportedPointRanges = [];

    private void UpdateLocationSyncWorld(ulong? reportedMap)
    {
        _locationSyncWorld = null;
        if (reportedMap is not { } id || _assets.Maps.Map(MapId) is not { WorldId: > 0 } map)
            return;

        // The client groups point ranges by world, including neighbouring subregions of the same world.
        if (id == 0 || _assets.Maps.Map(id)?.WorldId == map.WorldId)
        {
            _locationSyncWorld = map.WorldId;
            _reportedPointRanges.Clear();
        }
    }

    public PointRangeReport ReportPointRange(PointRangeEvent point)
    {
        if (Phase != MapPhase.Loaded || _locationSyncWorld is not { } world
            || _assets.Maps.Map(point.MapId)?.WorldId != world || !point.Contains(Position))
            return PointRangeReport.OutsideRange;

        return _reportedPointRanges.Add(point.Id) ? PointRangeReport.Accepted : PointRangeReport.AlreadyReported;
    }
}
