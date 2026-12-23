using Google.Protobuf;
using Lunaria.Game.Logging;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCExposeGetLineData ExposeLines(IReadOnlyList<ulong> lineIds)
    {
        using var operation = BeginOperation();
        RefreshExposeDay();
        return Expose.QueryLines(lineIds);
    }

    public SCExposeGetRegionCount ExposeRegions(IReadOnlyList<ulong> regionIds)
    {
        using var operation = BeginOperation();
        RefreshExposeDay();
        return Expose.QueryRegions(regionIds);
    }

    internal void RefreshExposeDay()
    {
        foreach (var message in AdvanceExposeDay())
            _changes.Add(message);
    }

    private IReadOnlyList<IMessage> AdvanceExposeDay()
    {
        var reset = Expose.AdvanceDay(UtcNow);
        if (!reset.Any) return [];

        var messages = new List<IMessage>(2);

        if (reset.LinesCleared)
            messages.Add(new SCExposeLineResetNtf());

        if (reset.RegionsCleared)
            messages.Add(new SCExposeRegionCountReset());
        return messages;
    }

    private int? CheckExposeBattleLimits(CSLeaveBattle report)
    {
        RefreshExposeDay();
        var regionId = report.BattleEndInfo?.BlockId ?? 0;
        var region = assets.Maps.Map(regionId);
        var world = assets.Maps.Map(Map.MapId)?.WorldId;

        if (region is null || world is null || region.WorldId != world)
        {
            Log.Flag("exposure battle leave reported invalid subregion {RegionId} on map {MapId}", regionId, Map.MapId);
            return (int)EnmTextCode.EnmTextBattleStateNotMatch;
        }

        if (report.ExposeLineId != 0)
        {
            if (assets.Expose.LineLimit(report.ExposeLineId) is not {} line || line.MapCfgId != world)
            {
                Log.Flag("exposure battle leave reported invalid line {LineId} in world {WorldId}", report.ExposeLineId, world);
                return (int)EnmTextCode.EnmTextInvalidArgs;
            }
            if (Expose.IsLineAtLimit(report.ExposeLineId)) return (int)EnmTextCode.EnmTextExposeLineLimit;
        }
        return Expose.IsRegionAtLimit(regionId) ? (int)EnmTextCode.EnmTextExposeRegionLimit : null;
    }

    private IReadOnlyList<IMessage> SettleExposeBattle(CSLeaveBattle report)
    {
        var messages = new List<IMessage>();

        if (report.ExposeLineId != 0 && Expose.RecordLineExpose(report.ExposeLineId) is {} lineCount)
            messages.Add(new SCExposeLineUpdateNtf {
                Lines = { new ExposeLineData { LineId = report.ExposeLineId, ExposeCount = lineCount } }
            });
        // WorldRegion.GetCurrentMapID supplies the logical subregion, not GetCurrentWorldID.
        var regionId = report.BattleEndInfo!.BlockId;

        if (Expose.RecordRegionExpose(regionId) is {} regionCount)
            messages.Add(new SCExposeRegionCountChange {
                Regions = { new ExposeRegionData { RegionId = regionId, ExposeCount = regionCount } }
            });
        return messages;
    }
}
