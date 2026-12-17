using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class DailyMissionAssets
{
    private readonly FrozenDictionary<uint, PDailyMissionTable> _missions;
    private readonly FrozenDictionary<string, PDailyMissionTable[]> _byCounter;
    private readonly FrozenDictionary<uint, IReadOnlyList<ItemGrant>> _rewards;

    public DailyMissionAssets(IReadOnlyDictionary<string, PDailyMissionTable> missions,
        IReadOnlyDictionary<string, PDailyMissionRewardTable> rewards, ItemAssets items)
    {
        _missions = missions.Values.ToFrozenDictionary(row => row.Id);
        Missions = _missions.Values.OrderBy(row => row.Id).ToArray();
        Rewards = rewards.Values.OrderBy(row => row.NeedActivePoint).ThenBy(row => row.Id).ToArray();
        if (Missions.Count == 0 || Rewards.Count == 0)
            throw new ResourceException("P_DailyMissionTable.json", "daily missions and rewards must not be empty");
        if (Missions.Any(row => row.NeedCount == 0 || row.NeedCount > uint.MaxValue || !Enum.IsDefined(row.SubType))
            || Missions.Aggregate(0UL, (total, row) => total + row.ActivePoint) > uint.MaxValue)
            throw new ResourceException("P_DailyMissionTable.json", "daily progress and points must fit the protocol fields");
        _byCounter = Missions.GroupBy(row => UnlockAssets.Key(row.SubType, row.Args)).ToFrozenDictionary(group => group.Key, group => group.ToArray());
        _rewards = Rewards.ToFrozenDictionary(row => row.Id, row => RewardStrings.Parse(row.Id, row.Items));
        foreach (var reward in _rewards.Values.SelectMany(grants => grants))
            if (!items.Exists(reward.ItemId))
                throw new ResourceException("P_DailyMissionRewardTable.json", $"unknown reward item {reward.ItemId}");
    }

    public IReadOnlyList<PDailyMissionTable> Missions { get; }
    public IReadOnlyList<PDailyMissionRewardTable> Rewards { get; }
    public IEnumerable<EventRequirement> Requirements => Missions.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));
    public PDailyMissionTable? Mission(uint id) => _missions.GetValueOrDefault(id);
    public IReadOnlyList<PDailyMissionTable> ForEvent(GlobalEventSub type, IReadOnlyList<string> args) =>
        _byCounter.GetValueOrDefault(UnlockAssets.Key(type, args)) ?? [];
    public IReadOnlyList<ItemGrant> RewardItems(uint id) => _rewards.GetValueOrDefault(id) ?? [];
}
