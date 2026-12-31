using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class ChallengeStageAssets
{
    private readonly Dictionary<uint, PChallengeStageActivityConfig> _configs;
    private readonly Dictionary<uint, PChallengeStageActivityLevel> _levels;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly ActivityAssets _activities;
    public IReadOnlyList<PChallengeStageActivityReward> Rewards { get; }

    internal ChallengeStageAssets(GameData data)
    {
        _activities = data.Activities;
        _configs = data.PChallengeStageActivityConfig.Values.ToDictionary(row => row.ActivityId);
        _levels = data.PChallengeStageActivityLevel.Values.ToDictionary(row => row.Id);
        Rewards = data.PChallengeStageActivityReward.Values.OrderBy(row => row.Id).ToArray();
        _rewards = Rewards.ToDictionary(row => row.Id, row => data.SystemDrops.RequireFixedRewards(row.Drop));

        if (_levels.Values.Any(row => !_configs.ContainsKey(row.ActivityId) || row.PreLevelId != 0
                                                                            && (!_levels.TryGetValue(row.PreLevelId, out var previous) ||
                                                                                previous.ActivityId != row.ActivityId)
                                                                            || new[] {
                                                                                row.Condition1Value, row.Condition2Value, row.Condition3Value
                                                                            }.Any(values => values.Count > 1)
                                                                            || row.UnlockAddSeconds >= TimeSpan.FromDays(1).TotalSeconds
                                                                            || row.UnlockAfterStartDay > 0 &&
                                                                            _activities.Window(row.ActivityId).Start is null)
            || _levels.Values.GroupBy(row => row.ActivityId).Any(group => group.Count() > (int)EnmSizeLimit.MaxChallengeStageLevelLen)
            || Rewards.Any(row => !_configs.ContainsKey(row.ActivityId) || !Enum.IsDefined(row.Type)
                                                                        || row.LevelIdList.Count == 0 || row.LevelIdList.Any(id =>
                                                                            !_levels.TryGetValue(id, out var level) ||
                                                                            level.ActivityId != row.ActivityId)
                                                                        || row.Type == ChallengeRewardType.TotalScore &&
                                                                        !uint.TryParse(row.Param1, CultureInfo.InvariantCulture, out _)))
            throw new ResourceException("Challenge activities", "Unsupported or inconsistent native challenge rules");
    }

    public PChallengeStageActivityConfig? Config(uint id) => _configs.GetValueOrDefault(id);
    public PChallengeStageActivityLevel? Level(uint id) => _levels.GetValueOrDefault(id);

    public IReadOnlyList<PChallengeStageActivityLevel> Levels(uint activity) =>
        _levels.Values.Where(row => row.ActivityId == activity).OrderBy(row => row.Id).ToArray();

    public IReadOnlyList<ItemGrant> Reward(uint id) => _rewards[id];

    public DateTimeOffset? UnlockTime(PChallengeStageActivityLevel row)
    {
        if (row.UnlockAfterStartDay == 0 && row.UnlockAddSeconds == 0) return null;

        var start = _activities.Window(row.ActivityId).Start ?? throw new ResourceException("Challenge activity", "Missing scheduled start");
        return GameDay.Start(start).AddDays(Math.Max(1, row.UnlockAfterStartDay) - 1).AddSeconds(row.UnlockAddSeconds);
    }

    public IReadOnlyList<uint> Stars(PChallengeStageActivityLevel row, uint score)
    {
        var conditions = new[] { row.Condition1Value, row.Condition2Value, row.Condition3Value };

        return conditions.Select((values, index) => (Values: values, Index: checked((uint)index + 1)))
            .Where(condition => condition.Values is [var threshold] &&
                                (_configs[row.ActivityId].SaveMinValue ? score <= threshold : score >= threshold))
            .Select(condition => condition.Index).ToArray();
    }
}
