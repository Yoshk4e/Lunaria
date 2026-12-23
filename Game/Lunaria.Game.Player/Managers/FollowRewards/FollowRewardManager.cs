using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record FollowRewardSave
{
    public IReadOnlyList<uint> Followed { get; init; } = [];
    public IReadOnlyList<uint> Claimed { get; init; } = [];
}

public sealed partial class FollowRewardManager(FollowRewardAssets assets) : TrackedObject
{
    private FollowRewardSave __tracked_state = new();
    [Tracked] private partial FollowRewardSave _state { get; set; }
    public FollowRewardSave Save => _state;
    public SCFollowRewardRsp Query() => new() { RewardIds = { _state.Claimed }, FollowedIds = { _state.Followed } };

    public SCFollowReportRsp Report(IReadOnlyList<uint> ids)
    {
        var combined = _state.Followed.Concat(ids).Distinct().Order().ToArray();

        var code = ids.Count > (int)EnmSizeLimit.MaxFollowRewardNum ? (int)EnmTextCode.EnmTextFollowRewardReqTooLarge
            : ids.Any(id => !assets.HasChannel(id)) ? (int)EnmTextCode.EnmTextFollowRewardIdInvalid
            : combined.Length > (int)EnmSizeLimit.MaxFollowRewardNum ? (int)EnmTextCode.EnmTextFollowRewardRecordFull : 0;
        if (code == 0) _state = _state with { Followed = combined };
        return new() { Result = code, FollowIds = { _state.Followed } };
    }

    public int CheckClaim(IReadOnlyList<uint> ids) => ids.Count == 0 || ids.Count > (int)EnmSizeLimit.MaxFollowRewardNum ?
        (int)EnmTextCode.EnmTextFollowRewardReqTooLarge :
        ids.Distinct().Count() != ids.Count || ids.Any(id => !assets.HasReward(id)) ?
            (int)EnmTextCode.EnmTextFollowRewardIdInvalid :
            ids.Any(_state.Claimed.Contains) ?
                (int)EnmTextCode.EnmTextFollowRewardAlreadyClaimed :
                ids.Any(id => id > _state.Followed.Count) ?
                    (int)EnmTextCode.EnmTextFollowRewardNotFollowed :
                    0;

    public void Claim(IReadOnlyList<uint> ids) => _state = _state with { Claimed = _state.Claimed.Concat(ids).Order().ToArray() };

    public void Load(FollowRewardSave state)
    {
        if (state.Followed.Count > (int)EnmSizeLimit.MaxFollowRewardNum || state.Claimed.Count > (int)EnmSizeLimit.MaxFollowRewardNum
                                                                        || state.Followed.Distinct().Count() != state.Followed.Count ||
                                                                        state.Claimed.Distinct().Count() != state.Claimed.Count
                                                                        || state.Followed.Any(id => !assets.HasChannel(id)) ||
                                                                        state.Claimed.Any(id =>
                                                                            !assets.HasReward(id) || id > state.Followed.Count))
            throw new InvalidDataException("Invalid saved social follow rewards");

        _state = state;
        AcceptLoadedState();
    }
}
