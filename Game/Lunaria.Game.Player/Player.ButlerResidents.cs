using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCHouseInteriorDataRsp ButlerInteriorData(uint house, bool useTeleport)
    {
        using var operation = BeginOperation();
        var reply = new SCHouseInteriorDataRsp { HouseId = house };

        reply.Result = !assets.Butlers.HasHouse(house) ? (int)EnmTextCode.EnmTextHouseNotInterior
            : !Houses.IsOwned(house) ? (int)EnmTextCode.EnmTextHouseNotBuy : 0;
        if (reply.Result != 0) return reply;

        if (useTeleport)
        {
            var skill = Butlers.Effects(id => id == house && Houses.IsOwned(id))
                .FirstOrDefault(row => row.SkillEffectType == Resources.Tables.ButlerSkillEffect.TeleportToHouse);

            if (skill is null) reply.TeleportResult = (int)EnmTextCode.EnmTextHouseNotUnlock;
            else RecordButlerUse(skill.SkillGroup);
        }
        reply.Furniture = Furniture.Interior(house, Houses.IsOwned);
        return reply;
    }

    public SCStationInteriorResidentRsp SetHouseResidents(uint house, IReadOnlyList<ulong> residents, ulong butler)
    {
        using var operation = BeginOperation();
        var code = CheckHouseResidents(house, residents, butler);
        var existing = Butlers.Residents(house);

        if (code == 0 && (existing.Housekeeper != butler || !existing.Characters.SequenceEqual(residents)))
        {
            var invited = residents.Except(Butlers.Residents(house).Characters).Count();
            SettleButlers();
            IntelRiskData();
            Butlers.PauseHouse(house, UtcNow);
            Butlers.SetResidents(house, residents, butler);
            RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.InteriorInviteResident), checked((uint)invited));
            SettleButlers();
            RefreshButlerEffects();
            _changes.Add(new SCHouseButlerPendingNtf { HouseId = house, PendingList = { Butlers.Pending(house, Houses.IsOwned) } });
            RefreshGlobalUnlocks();
        }
        var state = Butlers.Residents(house);

        return new SCStationInteriorResidentRsp {
            Result = code, InteriorInfo = new HouseInteriorResidentInfo {
                HouseId = house, ResidentCharUid = { state.Characters }, HousekeeperCharUid = state.Housekeeper
            }
        };
    }

    private int CheckHouseResidents(uint house, IReadOnlyList<ulong> residents, ulong butler)
    {
        if (assets.Butlers.Interior(house) is not {} rule) return (int)EnmTextCode.EnmTextHouseNotInterior;
        if (!Houses.IsOwned(house)) return (int)EnmTextCode.EnmTextHouseNotBuy;

        if (residents.Count > rule.ResidentCount || residents.Distinct().Count() != residents.Count
                                                 || butler != 0 && !residents.Contains(butler)) return (int)EnmTextCode.EnmTextInvalidArgs;

        foreach (var uid in residents)
        {
            if (Characters.Get(uid) is not {} character || assets.Affinity.Level(character.CharacterId, 1) is null
                                                        || Affinities.Level(uid) < rule.ResidentIntimacyLevel
                                                        || Butlers.Production.Residents.Any(row =>
                                                            row.House != house && row.Characters.Contains(uid)))
                return (int)EnmTextCode.EnmTextInvalidArgs;
        }

        if (rule.SameGender && residents.Select(uid => assets.Characters.Gender(Characters.Get(uid)!.CharacterId)).Distinct().Count() > 1)
            return (int)EnmTextCode.EnmTextInvalidArgs;

        return 0;
    }
}
