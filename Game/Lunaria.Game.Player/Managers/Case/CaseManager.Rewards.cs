using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class CaseManager
{
    public int CheckReward(ulong id)
    {
        if (id > uint.MaxValue || !_states.TryGetValue((uint)id, out var state)) return (int)EnmTextCode.EnmTextCaseNotExist;
        if (!IsFinished(state)) return (int)EnmTextCode.EnmTextCaseNotFinished;
        if (state.RewardClaimed) return (int)EnmTextCode.EnmTextCaseRewardAlreadyClaimed;
        return assets.Cases.Get(id)!.Reward == 0 ? (int)EnmTextCode.EnmTextCaseNoReward : 0;
    }

    public void MarkRewardClaimed(uint id)
    {
        _states[id] = _states[id] with { RewardClaimed = true };
        Notify(id);
    }

    public SCCaseMarkVideoPlayedRsp MarkVideo(ulong id, uint video)
    {
        var response = new SCCaseMarkVideoPlayedRsp { CaseId = id, VideoPlayid = video };
        if (id > uint.MaxValue || !_states.TryGetValue((uint)id, out var state))
            response.Result = (int)EnmTextCode.EnmTextCaseNotExist;
        else if (!assets.Cases.HasVideo(state.CaseId, video)) response.Result = (int)EnmTextCode.EnmTextCaseVideoPlayidInvalid;
        else if (state.VideoPlayedIds.Count >= (int)EnmSizeLimit.MaxCaseVideoPlayedLen && !state.VideoPlayedIds.Contains(video))
            response.Result = (int)EnmTextCode.EnmTextCaseVideoPlayedFull;
        else
        {
            _states[state.CaseId] = state with { VideoPlayedIds = state.VideoPlayedIds.Add(video) };
            Notify(state.CaseId);
        }
        return response;
    }
}
