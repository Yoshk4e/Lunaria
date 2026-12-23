using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class InteriorTaskAssets
{
    private readonly Dictionary<uint, PHouseInteriorTaskTable> _tasks;
    private readonly Dictionary<uint, PHouseInteriorChapterTable> _chapters;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _taskRewards;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _chapterRewards;
    public IEnumerable<PHouseInteriorTaskTable> Tasks => _tasks.Values.OrderBy(row => row.Id);
    public IEnumerable<PHouseInteriorChapterTable> Chapters => _chapters.Values.OrderBy(row => row.ChapterId);
    public IEnumerable<EventRequirement> Requirements => Tasks.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));

    internal InteriorTaskAssets(GameData data)
    {
        _tasks = data.PHouseInteriorTaskTable.Values.ToDictionary(row => row.Id);
        _chapters = data.PHouseInteriorChapterTable.Values.ToDictionary(row => row.ChapterId);

        if (_tasks.Count > (int)EnmSizeLimit.MaxHouseInteriorTaskNum || _chapters.Count > (int)EnmSizeLimit.MaxHouseInteriorChapterNum
                                                                     || _tasks.Values.Any(row =>
                                                                         row.Id == 0 || row.NeedCount == 0 || row.NeedCount > uint.MaxValue ||
                                                                         !_chapters.ContainsKey(row.ChapterId))
                                                                     || _chapters.Values.Any(row =>
                                                                         row.FinishTaskCount == 0 || row.FinishTaskCount >
                                                                         _tasks.Values.Count(task => task.ChapterId == row.ChapterId)))
            throw new ResourceException("Interior tasks", "Invalid native task or chapter definitions");

        _taskRewards = _tasks.Values.ToDictionary(row => row.Id, row => Rewards(data, row.Id, row.RewardList));
        _chapterRewards = _chapters.Values.ToDictionary(row => row.ChapterId, row => Rewards(data, row.Id, row.RewardList));
    }

    public PHouseInteriorTaskTable? Task(uint id) => _tasks.GetValueOrDefault(id);
    public PHouseInteriorChapterTable? Chapter(uint id) => _chapters.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant> TaskRewards(uint id) => _taskRewards[id];
    public IReadOnlyList<ItemGrant> ChapterRewards(uint id) => _chapterRewards[id];

    private static IReadOnlyList<ItemGrant> Rewards(GameData data, uint id, IEnumerable<string> values) => RewardStrings.Parse(id, values)
        .Select(item => item with {
            ItemId = data.Items.Exists(item.ItemId) ?
                item.ItemId :
                data.Items.CurrencyItemFor(checked((int)item.ItemId)) ??
                throw new ResourceException("Interior tasks", $"Unknown reward {item.ItemId}")
        }).ToArray();

    public static bool MatchesComparison(string filter, uint value)
    {
        var parts = filter.Split(',', StringSplitOptions.TrimEntries);
        var target = uint.Parse(parts[0], CultureInfo.InvariantCulture);
        if (target == 0) return true;

        return (parts.Length == 1 ? "=" : parts[1]) switch {
            "=" => value == target,
            ">" => value > target,
            ">=" => value >= target,
            "<" => value < target,
            "<=" => value <= target,
            _ => throw new ResourceException("Interior task arguments", $"Unknown comparison {filter}")
        };
    }
}
