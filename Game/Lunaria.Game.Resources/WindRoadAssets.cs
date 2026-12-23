using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class WindRoadAssets
{
    private readonly Dictionary<ulong, PDuctInstanceObject> _roads;

    internal WindRoadAssets(GameData data)
    {
        _roads = data.PDuctInstanceObject.Values.ToDictionary(row => row.Id);

        if (_roads.Values.Any(row => row.Id == 0 || !data.PMapDataTable.Values.Any(map => map.Id == row.SubRegionId)
                                                 || row.TaskCompletion > 100 || row.CostId == 0 && row.CostCount != 0
                                                 || row.CostId != 0 && (row.CostCount == 0 ||
                                                                        !data.PMoneyTable.Values.Any(money => money.Id == row.CostId)))
            || _roads.Values.GroupBy(row => row.SubRegionId).Any(group => group.Count() > (int)EnmSizeLimit.MaxSubRegionUnlockedWindRoadNum))
            throw new ResourceException("P_DuctInstanceObject.json", "Invalid wind-road regions, costs or protocol capacity");
    }

    public IReadOnlyCollection<PDuctInstanceObject> Roads => _roads.Values;
    public PDuctInstanceObject? Road(ulong id) => _roads.GetValueOrDefault(id);
}
