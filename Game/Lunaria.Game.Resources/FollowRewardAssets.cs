namespace Lunaria.Game.Resources;

public sealed class FollowRewardAssets
{
    private readonly HashSet<uint> _channels;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;

    internal FollowRewardAssets(GameData data)
    {
        _channels = data.PFollowChannelTable.Values.Where(row => row.BEnable).Select(row => row.Id).ToHashSet();
        _rewards = data.PFollowAwardTable.Values.ToDictionary(row => row.Id, row => data.SystemDrops.RequireFixedRewards(row.DropId));
    }

    public bool HasChannel(uint id) => _channels.Contains(id);
    public bool HasReward(uint id) => _rewards.ContainsKey(id);
    public IReadOnlyList<ItemGrant> Reward(uint id) => _rewards[id];
}
