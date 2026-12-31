using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed record PlayerLevelReward(uint Level, uint BreakthroughTask, IReadOnlyList<ItemGrant> Rewards)
{
    public bool IsMilestone => BreakthroughTask != 0;
}

public sealed class PlayerLevelRewardAssets
{
    private readonly Dictionary<uint, PlayerLevelReward> _levels;
    public IReadOnlyList<PlayerLevelReward> Levels { get; }

    internal PlayerLevelRewardAssets(GameData data)
    {
        var milestones = data.PWorldLevelTable.Values.Where(row => row.RequireTeamLevel != 0)
            .GroupBy(row => row.RequireTeamLevel).ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).First());

        _levels = data.PTeamLevelTable.Values.ToDictionary(row => row.Id, row => new PlayerLevelReward(row.Id,
            milestones.GetValueOrDefault(row.Id)?.RequestTaskId ?? 0, data.SystemDrops.RequireFixedRewards(row.LevelRewardDrop)));

        if (_levels.Count > (int)EnmSizeLimit.MaxPlayerLevelRewardClaimedLen || milestones.Keys.Any(level => !_levels.ContainsKey(level))
                                                                             || milestones.Values.Any(row =>
                                                                                 row.RequestTaskId == 0 ||
                                                                                 !data.Tasks.TaskExists(TaskAssets.QuestMain,
                                                                                     row.RequestTaskId)))
            throw new ResourceException("Player level rewards", "Invalid native levels or breakthrough quests");

        Levels = _levels.Values.OrderBy(row => row.Level).ToArray();
    }

    public bool HasLevel(uint level) => _levels.ContainsKey(level);
}
