using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Gameplay;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private Dictionary<uint, ulong>? _butlerProgressSnapshot;

    private ulong ButlerProgress(PHouseInteriorButlerSkillTable row) => row.SubType == 0 ?
        0 :
        GlobalEvents.Progress(row.SubType, row.Args, CurrentGlobalProgress);

    public SCHouseButlerInfoRsp ButlerInfo(uint house)
    {
        using var operationTime = BeginOperation();
        var reply = new SCHouseButlerInfoRsp { HouseId = house };

        reply.Result = !assets.Butlers.HasHouse(house) ? (int)EnmTextCode.EnmTextHouseNotInterior
            : !Houses.IsOwned(house) ? (int)EnmTextCode.EnmTextHouseNotBuy : 0;

        if (reply.Result == 0)
        {
            SettleButlers();
            reply.SkillList.AddRange(Butlers.SkillData(Houses.IsOwned, ButlerProgress, UtcNow));
            reply.PendingList.AddRange(Butlers.Pending(house, Houses.IsOwned));
            _butlerProgressSnapshot = reply.SkillList.ToDictionary(row => row.SkillGroup, row => row.ConditionProgress);
        }
        return reply;
    }

    public SCHouseButlerUpgradeSkillRsp UpgradeButlerSkill(uint group)
    {
        using var operationTime = BeginOperation();
        var code = Butlers.CheckUpgrade(group, Houses.IsOwned, ButlerProgress);

        if (code == 0)
        {
            SettleButlers();
            IntelRiskData();
            var next = assets.Butlers.Skill(group, Butlers.Level(group, Houses.IsOwned) + 1)!;
            var cost = assets.Butlers.Cost(group, next.SkillLevel);

            code = Purchase(next.DefaultUnlock ? [] : cost.Items, next.DefaultUnlock ? [] : cost.Money, () => {
                Butlers.ApplyUpgrade(group, Houses.IsOwned);
                return 0;
            }, EnmItemReason.EnmItemChangeHouseInteriorButlerSkillCost);

            if (code == 0)
            {
                var progressType = next.SkillLevel == 1 ? GlobalEventSub.InteriorUnlockButlerSkill : GlobalEventSub.InteriorUpgradeButlerSkill;
                RecordProgress(assets.Unlocks.ArgEvents(progressType, group).Concat(assets.Unlocks.CountEvents(progressType)), 1);
                RefreshButlerEffects();
                SettleButlers();
            }
        }
        return new SCHouseButlerUpgradeSkillRsp { Result = code, SkillList = { Butlers.SkillData(Houses.IsOwned, ButlerProgress, UtcNow) } };
    }

    private void RefreshButlerProgress()
    {
        if (_butlerProgressSnapshot is null) return;

        foreach (var row in Butlers.SkillData(Houses.IsOwned, ButlerProgress, UtcNow))
        {
            if (_butlerProgressSnapshot.GetValueOrDefault(row.SkillGroup) != row.ConditionProgress)
                _changes.Add(new SCHouseButlerProgressNtf { SkillGroup = row.SkillGroup, ConditionProgress = row.ConditionProgress });
            _butlerProgressSnapshot[row.SkillGroup] = row.ConditionProgress;
        }
    }

    private void SettleButlers()
    {
        foreach (var house in Butlers.Settle(UtcNow, Houses.IsOwned, RandomSources.Loot))
            _changes.Add(new SCHouseButlerPendingNtf { HouseId = house, PendingList = { Butlers.Pending(house, Houses.IsOwned) } });
    }

    private void RecordButlerUse(uint group, uint count = 1) => RecordProgress(
        assets.Unlocks.ArgEvents(GlobalEventSub.InteriorUseButlerSkill, group)
            .Concat(assets.Unlocks.CountEvents(GlobalEventSub.InteriorUseButlerSkill)), count);

    private void RefreshButlerEffects()
    {
        _changes.Add(VehicleHorseParams());
        _changes.Add(IntelRiskNotification());
        Gameplay.Publish(new VitalsChanged(Characters.All.Select(character => character.InstId).ToArray()));
    }

    public SCIntelRiskValueRsp IntelRiskData()
    {
        using var operation = BeginOperation();
        var bonus = Butlers.Scalar(ButlerSkillEffect.IntelStaminaLimit, Houses.IsOwned);
        IntelRisk.Settle(UtcNow, bonus);
        return IntelRisk.Query(bonus);
    }

    private SCIntelRiskValueNtf IntelRiskNotification()
    {
        var data = IntelRiskData();

        return new SCIntelRiskValueNtf
            { RiskValue = data.RiskValue, RiskCapacity = data.RiskCapacity, FullRecoverTime = data.FullRecoverTime };
    }
}
