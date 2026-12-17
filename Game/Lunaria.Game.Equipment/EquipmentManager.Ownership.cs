using Msg;

namespace Lunaria.Game.Equipment;

public sealed partial class EquipmentManager
{
    public SCEquipmentWear Wear(ulong uid, ulong owner, Func<ulong, uint?> characterLevel)
    {
        var response = new SCEquipmentWear { Uid = uid, OwnerUid = owner };
        if (Get(uid) is not { } entry)
            response.Result = (int)EnmTextCode.EnmTextEquipNotExist;
        else if (characterLevel(owner) is not { } level)
            response.Result = (int)EnmTextCode.EnmTextCharacterNotExist;
        else if (entry.OwnerUid == owner)
            response.Result = (int)EnmTextCode.EnmTextEquipAlreadyEquiped;
        else if (level < assets.Level(entry.Tid))
            response.Result = (int)EnmTextCode.EnmTextEquipLevelNotEnough;
        else
        {
            var displaced = _equipment.Values.FirstOrDefault(other => other.OwnerUid == owner && assets.Slot(other.Tid) == assets.Slot(entry.Tid));
            if (displaced is not null && entry.OwnerUid != 0
                && (characterLevel(entry.OwnerUid) is not { } oldLevel || oldLevel < assets.Level(displaced.Tid)))
            {
                response.Result = (int)EnmTextCode.EnmTextEquipLevelNotEnough;
                return response;
            }
            response.OtherUid = displaced?.Uid ?? 0;
            response.OtherOwnerUid = entry.OwnerUid;
            if (displaced is not null)
                _equipment[displaced.Uid] = displaced with { OwnerUid = entry.OwnerUid };
            _equipment[uid] = entry with { OwnerUid = owner };
        }
        return response;
    }

    public SCEquipmentUnWear Unwear(ulong uid, ulong owner)
    {
        var code = Get(uid) is not { } entry ? EnmTextCode.EnmTextEquipNotExist
            : entry.OwnerUid == 0 ? EnmTextCode.EnmTextEquipNotEquiped
            : owner == 0 || owner != entry.OwnerUid ? EnmTextCode.EnmTextEquipNotBelongToCharacter : 0;
        if (code == 0) _equipment[uid] = _equipment[uid] with { OwnerUid = 0 };
        return new SCEquipmentUnWear { Result = (int)code, Uid = uid, OwnerUid = owner };
    }

    public SCEquipmentLock SetLock(ulong uid, bool locked)
    {
        if (Get(uid) is not { } entry)
            return new SCEquipmentLock { Result = (int)EnmTextCode.EnmTextEquipNotExist, Uid = uid, LockState = locked };
        _equipment[uid] = entry with { Locked = locked };
        return new SCEquipmentLock { Result = 0, Uid = uid, LockState = locked };
    }

    public int CheckRemovable(ulong uid) => Get(uid) is not { } entry ? (int)EnmTextCode.EnmTextEquipNotExist
        : entry.OwnerUid != 0 ? (int)EnmTextCode.EnmTextEquipRefineCostEquipIsWearing
        : entry.Locked ? (int)EnmTextCode.EnmTextEquipRefineCostEquipIsLock : 0;
}
