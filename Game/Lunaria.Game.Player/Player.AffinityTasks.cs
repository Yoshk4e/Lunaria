using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private uint? GrantTaskAffinityQuota(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var character)
            || !TargetParameter.TryCount(action.ServerParam2, out var count) || count == 0
            || assets.Affinity.Level(character, 1) is null || (ulong)Affinities.TaskQuota(character) + count > uint.MaxValue)
            return null;

        Affinities.GrantTaskQuota(character, count);
        Tasks.MarkEffectApplied(action.TaskType, action.Id);
        var data = AffinityData();

        effects.Notifications.Add(new SCAffinityInfoUpdateNtf {
            AffinityList = { data.AffinityList }, TotalRemainingDayGiftCnt = data.TotalRemainingDayGiftCnt,
            DailyInviteRemainingCnt = data.DailyInviteRemainingCnt, TaskGiftQuotaList = { data.TaskGiftQuotaList }
        });
        return 1;
    }
}
