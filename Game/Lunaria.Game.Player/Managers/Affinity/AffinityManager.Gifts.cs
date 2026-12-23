using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record AffinityGiftRequest(ulong Uid, uint CharacterId, IReadOnlyList<ItemGrant> Items, bool IsInvite);
public sealed record AffinityGiftPlan(int Result, AffinitySave? Next, ulong ReturnRolls);

public sealed partial class AffinityManager
{
    private const uint Percent = 100;

    public AffinityGiftPlan PlanGift(AffinityGiftRequest request, Func<uint, bool> taskFinished)
    {
        var state = _state;
        var actor = Get(request.Uid);
        ulong returns = 0;

        foreach (var item in request.Items)
        {
            if (assets.Gift(item.ItemId) is not {} gift || item.Count == 0
                                                        || gift.LimitCharacters.Count != 0 &&
                                                        !gift.LimitCharacters.Contains(request.CharacterId))
                return new((int)EnmTextCode.EnmTextAffinityGiftCharacterLimited, null, 0);

            for (uint count = 0; count < item.Count; count++)
            {
                if (assets.Level(request.CharacterId, actor.Level) is not { Exp: > 0 } current
                    || actor.Exp >= current.Exp && assets.Level(request.CharacterId, actor.Level + 1) is { BreakTaskId: > 0 } next
                                                && !taskFinished(next.BreakTaskId))
                    return new((int)EnmTextCode.EnmTextAffinityStageMaxLevel, null, 0);

                var quota = ConsumeGiftQuota(state, actor, request);
                if (quota.Result != 0) return new(quota.Result, null, 0);

                state = quota.State;
                actor = quota.Character;
                var exp = checked((ulong)gift.BasicValue + (gift.PreferCharacters.Contains(request.CharacterId) ? gift.ExtraValue : 0));
                if (quota.Bonus) exp = checked(exp * (Percent + assets.Setting(AffinityConstant.EfficiencyExtraGainRate)) / Percent);

                actor = Gain(actor, request.CharacterId, exp, taskFinished) with {
                    TotalGifts = checked(actor.TotalGifts + 1),
                    DailyTotalGifts = checked(actor.DailyTotalGifts + 1)
                };
                var total = assets.TotalExp(request.CharacterId, actor.Level, actor.Exp);

                var returnMilestones = Math.Max(actor.ReturnMilestones,
                    assets.Milestones(total, AffinityConstant.ReturnGiftAffinityThreshold));

                var efficiencyMilestones = Math.Max(actor.EfficiencyMilestones,
                    assets.Milestones(total, AffinityConstant.EfficiencyUpAffinityThreshold));
                returns = checked(returns + returnMilestones - actor.ReturnMilestones);

                actor = actor with {
                    ReturnMilestones = returnMilestones,
                    EfficiencyMilestones = efficiencyMilestones,
                    ExtraGifts = checked(actor.ExtraGifts + (uint)(efficiencyMilestones - actor.EfficiencyMilestones)
                        * assets.Setting(AffinityConstant.EfficiencyExtraGiftCount))
                };
            }
        }
        return new(0, Replace(state, actor), returns);
    }

    private sealed record GiftQuotaResult(int Result, AffinitySave State, AffinityCharacterState Character, bool Bonus = false);

    private GiftQuotaResult ConsumeGiftQuota(AffinitySave state, AffinityCharacterState actor, AffinityGiftRequest request)
    {
        var daily = assets.Setting(AffinityConstant.MaxGiftLimitAllCharacter) - state.DailyGifts;

        if (actor.ExtraGifts > 0 && daily > 0)
            return new(0, state with { DailyGifts = state.DailyGifts + 1 }, actor with { ExtraGifts = actor.ExtraGifts - 1 }, true);

        var taskQuota = state.TaskQuotas.FirstOrDefault(row => row.CharacterId == request.CharacterId);

        if (!request.IsInvite && taskQuota is { Count: > 0 })
        {
            var remaining = taskQuota.Count - 1;
            var quotas = state.TaskQuotas.Where(row => row.CharacterId != request.CharacterId).ToList();
            if (remaining != 0) quotas.Add(taskQuota with { Count = remaining });
            return new(0, state with { TaskQuotas = quotas.OrderBy(row => row.CharacterId).ToArray() }, actor);
        }
        if (daily == 0) return new((int)EnmTextCode.EnmTextAffinityNotEnoughTotalGiftCnt, state, actor);

        if (actor.DailyGifts >= assets.Setting(AffinityConstant.MaxGiftLimitPerCharacter))
            return new((int)EnmTextCode.EnmTextAffinityNotEnoughGiftCnt, state, actor);

        return new(0, state with { DailyGifts = state.DailyGifts + 1 }, actor with { DailyGifts = actor.DailyGifts + 1 });
    }

    public void Apply(AffinityGiftPlan plan)
    {
        if (plan.Result != 0 || plan.Next is null) throw new InvalidOperationException("Cannot apply rejected affinity gift");

        _state = plan.Next;
    }
}
