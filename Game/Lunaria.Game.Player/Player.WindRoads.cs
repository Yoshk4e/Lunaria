using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool WindRoadRegionUnlocked(ulong region) => RegionProgress.Subregions.ContainsKey(region) || Map.MapId == region;

    private bool WindRoadGateMet(PDuctInstanceObject road) => WindRoadRegionUnlocked(road.SubRegionId)
                                                              && RegionProgress.CompletionPercent(road.SubRegionId) >= road.TaskCompletion
                                                              && assets.RegionProgress.SecurityLevel(
                                                                  RegionProgress.CompletionPercentForBattles(road.SubRegionId)) >=
                                                              road.SecurityLevel;

    /// <summary>
    /// A road with no cost, exploration or security requirement. The client shows one banner per notified road, so these
    /// are listed as unlocked from the start instead of being announced when their region is discovered.
    /// </summary>
    private bool IsOpenWindRoad(PDuctInstanceObject road) => road is { CostId: 0, TaskCompletion: 0 }
                                                             && road.SecurityLevel <= assets.RegionProgress.SecurityLevel(0);

    private IEnumerable<WindRoadData> WindRoadData(IEnumerable<ulong> ids) => ids.GroupBy(id => assets.WindRoads.Road(id)!.SubRegionId)
        .OrderBy(group => group.Key).Select(group => new WindRoadData { SubRegionId = group.Key, WindRoadId = { group.Order() } });

    internal void RefreshWindRoads()
    {
        var ids = assets.WindRoads.Roads.Where(road => road.CostId == 0 && !WindRoads.Has(road.Id) && WindRoadGateMet(road))
            .Select(road => road.Id).ToArray();
        if (ids.Length == 0) return;

        WindRoads.Unlock(ids);
        var earned = ids.Where(id => !IsOpenWindRoad(assets.WindRoads.Road(id)!));
        foreach (var group in WindRoadData(earned)) _changes.Add(new SCUnlockWindRoadNtf { WindRoadData = group });
    }

    public SCResUnlockedWindRoads UnlockedWindRoads()
    {
        using var operation = BeginOperation();
        RefreshGlobalUnlocks();
        var open = assets.WindRoads.Roads.Where(IsOpenWindRoad).Select(road => road.Id);
        return new() { WindRoads = { WindRoadData(WindRoads.Save.Unlocked.Union(open)) } };
    }

    public SCResUnlockWindRoadByCost UnlockWindRoadByCost(ulong id)
    {
        using var operation = BeginOperation();
        RefreshWindRoads();
        var reply = new SCResUnlockWindRoadByCost { WindRoadId = id };
        var road = assets.WindRoads.Road(id);

        reply.Result = road is null ? (int)EnmTextCode.EnmTextWindRoadNotFound
            : WindRoads.Has(id) ? (int)EnmTextCode.EnmTextWindRoadAlreadyUnlocked
            : road.CostId == 0 ? (int)EnmTextCode.EnmTextWindRoadNotCostUnlock
            : !WindRoadGateMet(road) ? (int)EnmTextCode.EnmTextWindRoadSubRegionLocked : 0;
        if (reply.Result != 0) return reply;

        reply.Result = Purchase([], [(checked((int)road!.CostId), road.CostCount)], () => {
            WindRoads.Unlock([id]);
            return 0;
        }, EnmItemReason.EnmItemChangeWindRoadCostUnlock);

        if (reply.Result == 0)
        {
            _changes.Add(new SCUnlockWindRoadNtf { WindRoadData = WindRoadData([id]).Single() });
            RefreshGlobalUnlocks();
        }
        return reply;
    }
}
