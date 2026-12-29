using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class AchievementAssets
{
    private readonly FrozenDictionary<uint, PAchievementTable> _rows;
    private readonly FrozenDictionary<uint, PAchievementGroupTable> _groups;
    private readonly FrozenDictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly FrozenDictionary<uint, IReadOnlyList<ItemGrant>> _groupRewards;
    private readonly FrozenDictionary<uint, IReadOnlyList<uint>> _members;

    public AchievementAssets(IReadOnlyDictionary<string, PAchievementTable> rows,
        IReadOnlyDictionary<string, PAchievementGroupTable> groups,
        IReadOnlyDictionary<string, PAchievementCategoryTable> categories, ItemAssets items)
    {
        _rows = rows.Values.ToFrozenDictionary(row => row.Id);
        _groups = groups.Values.ToFrozenDictionary(row => row.Id);
        var categoryIds = categories.Values.Select(row => row.Id).ToHashSet();
        foreach (var group in _groups.Values)
            if (!categoryIds.Contains(group.CategoryId))
                throw new ResourceException("P_AchievementGroupTable.json", $"group {group.Id} has unknown category {group.CategoryId}");
        foreach (var row in _rows.Values)
            if (!_groups.ContainsKey(row.GroupId) || row.NeedCount == 0 || !Enum.IsDefined(row.SubType))
                throw new ResourceException("P_AchievementTable.json", $"invalid achievement {row.Id}");
        _rewards = _rows.Values.ToFrozenDictionary(row => row.Id, row => Rewards(row.Id, row.Reward, items));
        _groupRewards = _groups.Values.ToFrozenDictionary(row => row.Id, row => Rewards(row.Id, row.Reward, items));
        _members = _groups.Keys.ToFrozenDictionary(id => id,
            id => (IReadOnlyList<uint>)_rows.Values.Where(row => row.GroupId == id).Select(row => row.Id).Order().ToArray());
    }

    public IReadOnlyList<PAchievementTable> All => _rows.Values.OrderBy(row => row.Id).ToArray();
    public IReadOnlyList<uint> Groups => _groups.Keys.Order().ToArray();
    public IEnumerable<EventRequirement> Requirements => _rows.Values.Select(row => new EventRequirement(row.SubType, row.ProgressTarget, row.Args));
    public PAchievementTable? Get(uint id) => _rows.GetValueOrDefault(id);
    public bool HasGroup(uint id) => _groups.ContainsKey(id);
    public IReadOnlyList<uint> Members(uint group) => _members.GetValueOrDefault(group) ?? [];
    public IReadOnlyList<ItemGrant> Reward(uint id) => _rewards.GetValueOrDefault(id) ?? [];
    public IReadOnlyList<ItemGrant> GroupReward(uint id) => _groupRewards.GetValueOrDefault(id) ?? [];

    private static IReadOnlyList<ItemGrant> Rewards(uint id, IEnumerable<string> entries, ItemAssets items)
    {
        var grants = RewardStrings.Parse(id, entries);
        foreach (var grant in grants)
            if (items.Get(grant.ItemId) is null)
                throw new ResourceException("P_AchievementTable.json", $"reward {id} references unknown item {grant.ItemId}");
        return grants;
    }
}
