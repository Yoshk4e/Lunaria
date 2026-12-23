using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record PlayerLevelRewardSave
{
    public IReadOnlyList<uint> Claimed { get; init; } = [];
}

public sealed partial class PlayerLevelRewardManager(PlayerLevelRewardAssets assets) : TrackedObject
{
    private PlayerLevelRewardSave __tracked_state = new();
    [Tracked] private partial PlayerLevelRewardSave _state { get; set; }
    public PlayerLevelRewardSave Save => _state;

    public IReadOnlyList<PlayerLevelReward> Claimable(uint level, Func<uint, bool> taskFinished, bool milestones) => assets.Levels
        .Where(row => row.IsMilestone == milestones && row.Level <= level && !_state.Claimed.Contains(row.Level)
                      && (!row.IsMilestone || taskFinished(row.BreakthroughTask))).ToArray();

    public int CheckClaim(IReadOnlyList<PlayerLevelReward> rewards) => rewards.Count == 0 ?
        (int)EnmTextCode.EnmTextPlayerLevelRewardNoClaimable :
        _state.Claimed.Count + rewards.Count > (int)EnmSizeLimit.MaxPlayerLevelRewardClaimedLen ?
            (int)EnmTextCode.EnmTextPlayerLevelRewardClaimOverflow :
            0;

    public void Claim(IReadOnlyList<PlayerLevelReward> rewards) => _state = _state with {
        Claimed = _state.Claimed.Concat(rewards.Select(row => row.Level)).Order().ToArray()
    };

    public SCPlayerLevelRewardDataRsp Query(uint level, Func<uint, bool> taskFinished) => new() {
        Nodes = {
            assets.Levels.Select(row => new PlayerLevelRewardNode {
                Level = row.Level, IsMilestone = row.IsMilestone,
                State = _state.Claimed.Contains(row.Level) ? EnmPlayerLevelRewardState.Claimed
                    : row.Level <= level && (!row.IsMilestone || taskFinished(row.BreakthroughTask)) ? EnmPlayerLevelRewardState.Claimable
                    : EnmPlayerLevelRewardState.NotReached
            })
        }
    };

    public void Load(PlayerLevelRewardSave state)
    {
        if (state.Claimed.Count > (int)EnmSizeLimit.MaxPlayerLevelRewardClaimedLen || state.Claimed.Distinct().Count() != state.Claimed.Count
                                                                                   || state.Claimed.Any(level => !assets.HasLevel(level)))
            throw new InvalidDataException("Invalid saved player-level reward claims");

        _state = state;
        AcceptLoadedState();
    }
}
