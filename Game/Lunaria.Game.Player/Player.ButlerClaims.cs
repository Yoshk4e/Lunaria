using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public sealed record ButlerClaimOutcome(int Result, IReadOnlyList<ButlerPendingInfo> Claimed);

    public ButlerClaimOutcome ClaimButlerPeriodic(uint house, uint group = 0)
    {
        using var operation = BeginOperation();
        if (!assets.Butlers.HasHouse(house)) return new((int)EnmTextCode.EnmTextHouseNotInterior, []);
        if (!Houses.IsOwned(house)) return new((int)EnmTextCode.EnmTextHouseNotBuy, []);

        if (group != 0 && (assets.Butlers.Skill(group, 1) is not {} skill || !ButlerManager.Periodic(skill.SkillEffectType)))
            return new((int)EnmTextCode.EnmTextInvalidArgs, []);

        SettleButlers();
        var timers = Butlers.Claimable(house, group);
        var pending = Butlers.Pending(house, Houses.IsOwned).Where(row => timers.Any(timer => timer.Group == row.SkillGroup)).ToArray();

        foreach (var timer in timers)
        {
            var row = assets.Butlers.Skill(timer.Group, Butlers.Level(timer.Group, Houses.IsOwned))!;

            if (timer.Experience.Any(value => Characters.Get(value.Character) is null
                                              || value.Amount > uint.MaxValue)) return new((int)EnmTextCode.EnmTextInvalidArgs, []);

            if (row.SkillEffectType == ButlerSkillEffect.ButlerExp && timer.Experience.Any(value =>
                    Characters.Get(value.Character)!.Level >= Characters.LevelCap(value.Character)))
                return new((int)EnmTextCode.EnmTextInvalidArgs, []);
        }
        Butlers.Claimed(timers, UtcNow);
        var delivery = GrantRewards(timers.SelectMany(timer => timer.Items), EnmItemReason.EnmItemChangeHouseInteriorButlerPeriodicReward);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);

        foreach (var timer in timers)
        {
            var row = assets.Butlers.Skill(timer.Group, Butlers.Level(timer.Group, Houses.IsOwned))!;

            if (row.SkillEffectType == ButlerSkillEffect.ButlerAffinity)
                pending.Single(info => info.SkillGroup == timer.Group).AffinityExp.Exp = GrantButlerAffinity(timer.Experience);
            else
                foreach (var reward in timer.Experience)
                    GrantCharacterExp(reward.Character, checked((uint)reward.Amount));
            RecordButlerUse(timer.Group);
        }
        _changes.Add(new SCHouseButlerPendingNtf { HouseId = house, PendingList = { Butlers.Pending(house, Houses.IsOwned) } });
        return new(0, pending);
    }

    private ulong GrantButlerAffinity(IReadOnlyList<ButlerExperience> rewards)
    {
        ulong total = 0;

        foreach (var reward in rewards)
        {
            var character = Characters.Get(reward.Character)!;
            if (assets.Affinity.Level(character.CharacterId, Affinities.Level(reward.Character))?.Exp is not > 0) continue;

            GainCharacterAffinity(reward.Character, reward.Amount);
            total = checked(total + reward.Amount);
        }
        return total;
    }
}
