using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private static readonly TimeSpan AffinityTaskRollbackInterval = TimeSpan.FromSeconds(1);
    [Untracked] private DateTimeOffset? _lastAffinityTaskRollback;

    public SCResAffinityInviteStart StartAffinityInvite(ulong uid, uint location, uint scenario)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();

        var reply = new SCResAffinityInviteStart {
            Result = CheckAffinityCharacter(uid), CharUid = uid, LocationId = location,
            DailyInviteRemainingCnt = Affinities.RemainingInvites
        };
        if (reply.Result != 0) return reply;

        var character = Characters.Get(uid)!;

        if (assets.Affinity.Scenarios(character.CharacterId, location) is not {} pool
            || !pool.First.Concat(pool.Repeat).Contains(scenario)) reply.Result = (int)EnmTextCode.EnmTextAffinityInviteLocationInvalid;
        else if (!assets.Affinity.LocationUnlocked(character.CharacterId, Affinities.Level(uid), location))
            reply.Result = (int)EnmTextCode.EnmTextAffinityInviteLocationLocked;
        else if (Affinities.RemainingInvites == 0) reply.Result = (int)EnmTextCode.EnmTextAffinityInviteNotEnoughCnt;
        if (reply.Result != 0) return reply;

        reply.InviteCnt = Affinities.StartInvite(uid, location, scenario).Count;
        reply.DailyInviteRemainingCnt = Affinities.RemainingInvites;

        _changes.Add(new SCAffinityInfoUpdateNtf {
            AffinityList = { CreateAffinityData().AffinityList }, TotalRemainingDayGiftCnt = Affinities.RemainingGifts,
            DailyInviteRemainingCnt = Affinities.RemainingInvites, TaskGiftQuotaList = { CreateAffinityData().TaskGiftQuotaList }
        });
        return reply;
    }

    public SCResAffinityRollbackTask RollbackAffinityTasks()
    {
        using var operation = BeginOperation();

        if (_lastAffinityTaskRollback is {} previous && UtcNow - previous < AffinityTaskRollbackInterval)
            return new() { Result = (int)EnmTextCode.EnmTextAffinityRollbackTaskTooFrequent };

        _lastAffinityTaskRollback = UtcNow;

        foreach (var data in Tasks.RollbackTransientActions())
            _changes.Add(new SCTaskProgressUpdateNtf
                { UpdatedData = data, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeReconnect });
        return new();
    }
}
