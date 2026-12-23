using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record ActivityPreviewItem(uint ItemId, uint Count);

public sealed record ActivityWindow(DateTimeOffset? Start, DateTimeOffset? End)
{
    public bool Contains(DateTimeOffset now) => (Start is null || now >= Start) && (End is null || now < End);
}

public sealed class ActivityAssets
{
    private const uint NaturalTime = 1;
    private readonly Dictionary<uint, PNewActivityTable> _rows;
    private readonly Dictionary<uint, ActivityWindow> _windows;
    private readonly Dictionary<uint, IReadOnlyList<ActivityPreviewItem>> _previews;
    private readonly Dictionary<uint, IReadOnlyList<ActivityPreviewItem>> _currencies;

    public ActivityAssets(
        IReadOnlyDictionary<string, PNewActivityTable> rows,
        ItemAssets items,
        IReadOnlyDictionary<uint, DateTimeOffset> taskActivityStarts
    )
    {
        _rows = rows.Values.ToDictionary(row => row.Id);
        All = _rows.Values.OrderByDescending(row => row.SortId).ThenBy(row => row.Id).ToArray();

        _windows = All.ToDictionary(row => row.Id,
            row => new ActivityWindow(ParseTime(row.StartTime, row.StartTimeType), ParseTime(row.EndTime, row.EndTimeType)));

        foreach (var (id, start) in taskActivityStarts)
        {
            if (!_rows.TryGetValue(id, out var row) || row.Type != ActivityType.Task || _windows[id].Start is not null ||
                start < DateTimeOffset.UnixEpoch)
                throw new ResourceException("Task activity start times", $"Invalid override for activity {id}");

            _windows[id] = _windows[id] with { Start = start };
        }
        _previews = All.ToDictionary(row => row.Id, row => ParseItems(row.RewardPreview));
        _currencies = All.ToDictionary(row => row.Id, row => ParseItems(row.CurrencyDisplay));

        foreach (var row in All)
        {
            var window = _windows[row.Id];

            if (window.Start is not null && window.End is not null && window.End <= window.Start)
                throw new ResourceException("P_NewActivityTable.json", $"activity {row.Id} ends before it starts");

            if (_previews[row.Id].Any(item => !items.Exists(item.ItemId)) || _currencies[row.Id].Any(item => !items.Exists(item.ItemId)))
                throw new ResourceException("P_NewActivityTable.json", $"activity {row.Id} references missing preview or currency items");
        }
    }

    public IReadOnlyList<PNewActivityTable> All { get; }
    public PNewActivityTable? Get(uint id) => _rows.GetValueOrDefault(id);
    public ActivityWindow Window(uint id) => _windows[id];
    public IReadOnlyList<ActivityPreviewItem> Preview(uint id) => _previews[id];
    public IReadOnlyList<ActivityPreviewItem> Currencies(uint id) => _currencies[id];

    private static DateTimeOffset? ParseTime(string value, uint type)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        if (type != NaturalTime || !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var timestamp))
            throw new ResourceException("P_NewActivityTable.json", $"unresolved activity time '{value}' (type {type})");

        return timestamp;
    }

    private static IReadOnlyList<ActivityPreviewItem> ParseItems(IEnumerable<string> values)
    {
        var tokens = values.SelectMany(value => value.Split(['#', '='], StringSplitOptions.TrimEntries)).ToArray();
        if (tokens.Length % 2 != 0) throw new ResourceException("P_NewActivityTable.json", "unpaired activity preview values");

        var result = new List<ActivityPreviewItem>();

        foreach (var pair in tokens.Chunk(2))
        {
            if (!uint.TryParse(pair[0], out var id) || id == 0 || !uint.TryParse(pair[1], out var count))
                throw new ResourceException("P_NewActivityTable.json", $"invalid activity item {string.Join('=', pair)}");

            result.Add(new ActivityPreviewItem(id, count));
        }
        return result;
    }
}
