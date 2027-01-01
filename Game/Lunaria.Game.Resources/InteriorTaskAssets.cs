using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class InteriorTaskAssets
{
    private readonly Dictionary<uint, PHouseInteriorTaskTable> _tasks;
    private readonly Dictionary<uint, PHouseInteriorChapterTable> _chapters;
    private readonly Dictionary<uint, IReadOnlyList<PHouseInteriorTaskTable>> _tasksByChapter;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _taskRewards;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _chapterRewards;
    public IReadOnlyList<PHouseInteriorTaskTable> Tasks { get; }
    public IReadOnlyList<PHouseInteriorChapterTable> Chapters { get; }
    public IEnumerable<EventRequirement> Requirements => Tasks.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));

    internal InteriorTaskAssets(GameData data)
    {
        _tasks = data.PHouseInteriorTaskTable.Values.ToDictionary(row => row.Id);
        _chapters = data.PHouseInteriorChapterTable.Values.ToDictionary(row => row.ChapterId);
        Tasks = Array.AsReadOnly(_tasks.Values.OrderBy(row => row.Id).ToArray());
        Chapters = Array.AsReadOnly(_chapters.Values.OrderBy(row => row.ChapterId).ToArray());
        _tasksByChapter = Tasks.GroupBy(row => row.ChapterId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<PHouseInteriorTaskTable>)Array.AsReadOnly(group.ToArray()));

        if (_tasks.Count > (int)EnmSizeLimit.MaxHouseInteriorTaskNum || _chapters.Count > (int)EnmSizeLimit.MaxHouseInteriorChapterNum
                                                                     || _tasks.Values.Any(row =>
                                                                         row.Id == 0 || row.NeedCount == 0 || row.NeedCount > uint.MaxValue ||
                                                                         !_chapters.ContainsKey(row.ChapterId))
                                                                     || _chapters.Values.Any(row =>
                                                                         row.FinishTaskCount == 0 || row.FinishTaskCount >
                                                                         TasksForChapter(row.ChapterId).Count))
            throw new ResourceException("Interior tasks", "Invalid native task or chapter definitions");

        _taskRewards = _tasks.Values.ToDictionary(row => row.Id, row => Rewards(data, row.Id, row.RewardList));
        _chapterRewards = _chapters.Values.ToDictionary(row => row.ChapterId, row => Rewards(data, row.Id, row.RewardList));
    }

    public PHouseInteriorTaskTable? Task(uint id) => _tasks.GetValueOrDefault(id);
    public PHouseInteriorChapterTable? Chapter(uint id) => _chapters.GetValueOrDefault(id);
    public IReadOnlyList<PHouseInteriorTaskTable> TasksForChapter(uint chapter) => _tasksByChapter.GetValueOrDefault(chapter) ?? [];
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
