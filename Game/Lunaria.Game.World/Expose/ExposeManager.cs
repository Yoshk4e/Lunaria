using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.World;

public sealed record ExposeCountEntry(ulong Id, uint Count);

public sealed record ExposeSave
{
    public long Day { get; init; }
    public IReadOnlyList<ExposeCountEntry> Lines { get; init; } = [];
    public IReadOnlyList<ExposeCountEntry> Regions { get; init; } = [];
}

public readonly record struct ExposeDayReset(bool LinesCleared, bool RegionsCleared)
{
    public static ExposeDayReset None => new(false, false);
    public bool Any => LinesCleared || RegionsCleared;
}

public sealed partial class ExposeManager(ExposeAssets assets) : TrackedObject
{
    public const int MaxLineQueryLength = (int)EnmSizeLimit.MaxLineExposeLen;
    public const int MaxRegionQueryLength = (int)EnmSizeLimit.MaxRegionExposeLen;

    private ExposeSave __tracked_state = new();
    [Tracked] private partial ExposeSave _state { get; set; }

    public ExposeSave Save => _state;

    public ExposeDayReset AdvanceDay(DateTimeOffset now)
    {
        var day = GameDay.Start(now).ToUnixTimeSeconds();
        if (day <= _state.Day) return ExposeDayReset.None;

        var reset = new ExposeDayReset(_state.Lines.Count > 0, _state.Regions.Count > 0);
        _state = new ExposeSave { Day = day };
        return reset;
    }

    public SCExposeGetMonsterList MonsterList(ulong subregion)
    {
        var response = new SCExposeGetMonsterList {
            Result = 0,
            Subregion = subregion
        };

        if (assets.ForSubregion(subregion) is not {} groups)
            return response;

        foreach (var group in groups)
        {
            var data = new ExposeNpcGroupData { NpcGroupId = group.NpcGroupId };

            data.BattleList.Add(group.Battles.Select(battle => new ExposeBattle {
                BattleId = battle.BattleId,
                Weight = battle.Weight
            }));
            response.NpcgroupData.Add(data);
        }

        return response;
    }

    public SCExposeGetLineData QueryLines(IReadOnlyList<ulong> lineIds)
    {
        if (lineIds.Count > MaxLineQueryLength)
            return new SCExposeGetLineData { Ret = (int)EnmTextCode.EnmTextInvalidArgs };

        var counts = _state.Lines.ToDictionary(row => row.Id, row => row.Count);
        var response = new SCExposeGetLineData();

        foreach (var id in lineIds.Distinct())
        {
            if (counts.TryGetValue(id, out var count))
                response.Lines.Add(new ExposeLineData { LineId = id, ExposeCount = count });
            else if (assets.LineLimit(id) is not null)
                response.Lines.Add(new ExposeLineData { LineId = id, ExposeCount = 0 });
        }
        return response;
    }

    public SCExposeGetRegionCount QueryRegions(IReadOnlyList<ulong> regionIds)
    {
        if (regionIds.Count > MaxRegionQueryLength)
            return new SCExposeGetRegionCount { Ret = (int)EnmTextCode.EnmTextInvalidArgs };

        var counts = _state.Regions.ToDictionary(row => row.Id, row => row.Count);
        var response = new SCExposeGetRegionCount();

        foreach (var id in regionIds.Distinct())
        {
            if (counts.TryGetValue(id, out var count))
                response.Regions.Add(new ExposeRegionData { RegionId = id, ExposeCount = count });
            else if (assets.RegionLimit(id) is not null)
                response.Regions.Add(new ExposeRegionData { RegionId = id, ExposeCount = 0 });
        }
        return response;
    }

    public uint LineCount(ulong lineId) =>
        _state.Lines.FirstOrDefault(row => row.Id == lineId)?.Count ?? 0;

    public bool IsLineAtLimit(ulong lineId) =>
        assets.LineLimit(lineId) is {} limit && LineCount(lineId) >= limit.LimitCount;

    public uint RegionCount(ulong regionId) =>
        _state.Regions.FirstOrDefault(row => row.Id == regionId)?.Count ?? 0;

    public bool IsRegionAtLimit(ulong regionId) =>
        assets.RegionLimit(regionId) is {} limit && RegionCount(regionId) >= limit.LimitCount;

    public uint? RecordRegionExpose(ulong regionId)
    {
        if (assets.RegionLimit(regionId) is not {} limit) return null;

        var current = RegionCount(regionId);
        if (current >= limit.LimitCount) return null;

        var next = checked(current + 1);

        _state = _state with {
            Regions = _state.Regions.Where(row => row.Id != regionId)
                .Append(new ExposeCountEntry(regionId, next)).OrderBy(row => row.Id).ToArray()
        };
        return next;
    }

    public uint? RecordLineExpose(ulong lineId)
    {
        if (assets.LineLimit(lineId) is not {} limit) return null;

        var current = LineCount(lineId);
        if (current >= limit.LimitCount) return null;

        var next = checked(current + 1);

        _state = _state with {
            Lines = _state.Lines
                .Where(row => row.Id != lineId)
                .Append(new ExposeCountEntry(lineId, next))
                .OrderBy(row => row.Id)
                .ToArray()
        };
        return next;
    }

    public void Load(ExposeSave state)
    {
        if (state.Day < 0 || state.Day == 0 && (state.Lines.Count > 0 || state.Regions.Count > 0))
            throw new InvalidDataException("Invalid saved exposure day");

        ValidateEntries(state.Lines, MaxLineQueryLength, assets.LineLimit, "line");
        ValidateEntries(state.Regions, MaxRegionQueryLength, assets.RegionLimit, "region");

        _state = new ExposeSave {
            Day = state.Day,
            Lines = state.Lines.OrderBy(row => row.Id).ToArray(),
            Regions = state.Regions.OrderBy(row => row.Id).ToArray()
        };
        AcceptLoadedState();
    }

    private static void ValidateEntries(
        IReadOnlyList<ExposeCountEntry> entries,
        int maxEntries,
        Func<ulong, ExposeLimitConfig?> lookup,
        string kind
    )
    {
        if (entries.Count > maxEntries)
            throw new InvalidDataException($"Saved exposure {kind} count exceeds {maxEntries}");

        var seen = new HashSet<ulong>();

        foreach (var entry in entries)
        {
            if (entry.Id == 0 || entry.Count == 0 || !seen.Add(entry.Id))
                throw new InvalidDataException($"Invalid saved exposure {kind} entry {entry.Id}");

            if (lookup(entry.Id) is not {} limit || entry.Count > limit.LimitCount)
                throw new InvalidDataException($"Saved exposure {kind} {entry.Id} exceeds native limit");
        }
    }
}
