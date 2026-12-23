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

    private IEnumerable<WindRoadData> WindRoadData(IEnumerable<ulong> ids) => ids.GroupBy(id => assets.WindRoads.Road(id)!.SubRegionId)
        .OrderBy(group => group.Key).Select(group => new WindRoadData { SubRegionId = group.Key, WindRoadId = { group.Order() } });

    internal void RefreshWindRoads()
    {
        var ids = assets.WindRoads.Roads.Where(road => road.CostId == 0 && !WindRoads.Has(road.Id) && WindRoadGateMet(road))
            .Select(road => road.Id).ToArray();
        if (ids.Length == 0) return;

        WindRoads.Unlock(ids);
        foreach (var group in WindRoadData(ids)) _changes.Add(new SCUnlockWindRoadNtf { WindRoadData = group });
    }

    public SCResUnlockedWindRoads UnlockedWindRoads()
    {
        using var operation = BeginOperation();
        RefreshGlobalUnlocks();
        return new() { WindRoads = { WindRoadData(WindRoads.Save.Unlocked) } };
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
