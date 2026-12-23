using Lunaria.Common;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record OwnedVehicle(ulong Uid, uint Id);

public sealed record VehicleState
{
    public bool Initialized { get; init; }
    public IReadOnlyList<OwnedVehicle> Owned { get; init; } = [];
    public IReadOnlyList<uint> Skins { get; init; } = [];
    public ulong EquippedUid { get; init; }
    public uint EquippedSkin { get; init; }
}

public sealed partial class VehicleManager(VehicleAssets assets) : TrackedObject
{
    private VehicleState __tracked_state = new();
    [Tracked] private partial VehicleState _state { get; set; }
    public VehicleState State => _state;
    public bool HasSkin(uint id) => _state.Skins.Contains(id);

    public void Initialize(GuidManager guid)
    {
        if (_state.Initialized) return;

        var vehicle = new OwnedVehicle(guid.Next(), assets.StarterVehicleId);
        var skin = assets.DefaultSkin(vehicle.Id);
        _state = new VehicleState { Initialized = true, Owned = [vehicle], Skins = [skin], EquippedUid = vehicle.Uid, EquippedSkin = skin };
    }

    public SCVehicleDataRsp Query()
    {
        var equipped = _state.Owned.FirstOrDefault(row => row.Uid == _state.EquippedUid);

        var reply = new SCVehicleDataRsp {
            Result = 0,
            Equipped = equipped is null ?
                null :
                new VehicleEquipped { Uid = equipped.Uid, Id = checked((int)equipped.Id), SkinId = checked((int)_state.EquippedSkin) },
            VehicleData = new VehicleData()
        };

        foreach (var id in assets.Ids)
        {
            var vehicle = _state.Owned.FirstOrDefault(row => row.Id == id);
            var data = new OneVehicleData { Uid = vehicle?.Uid ?? 0, Id = checked((int)id) };
            data.SkinIds.AddRange(_state.Skins.Where(skin => assets.Skin(skin)!.VehicleType == id).Select(skin => checked((int)skin)));

            if (vehicle is null) reply.VehicleData.Unowned.Add(data);
            else reply.VehicleData.Owned.Add(data);
        }
        return reply;
    }

    public SCVehicleChangeRsp Change(ulong uid, int skinId)
    {
        var vehicle = _state.Owned.FirstOrDefault(row => row.Uid == uid);
        var result = vehicle is null ? (int)EnmTextCode.EnmTextWrongParam : 0;
        var selected = skinId == 0 && vehicle is not null ? assets.DefaultSkin(vehicle.Id) : skinId > 0 ? (uint)skinId : 0;

        if (result == 0 && (assets.Skin(selected)?.VehicleType != vehicle!.Id || !HasSkin(selected)))
            result = (int)EnmTextCode.EnmTextVehicleSkinNotOwned;
        if (result == 0) _state = _state with { EquippedUid = uid, EquippedSkin = selected };
        return new SCVehicleChangeRsp { Result = result, Uid = _state.EquippedUid, SkinId = checked((int)_state.EquippedSkin) };
    }

    public int CheckSkin(uint skin)
    {
        if (assets.Skin(skin) is not {} row) return (int)EnmTextCode.EnmTextWrongParam;
        if (HasSkin(skin)) return (int)EnmTextCode.EnmTextVehicleSkinAlreadyOwned;

        return _state.Skins.Count(id => assets.Skin(id)!.VehicleType == row.VehicleType) >= (int)EnmSizeLimit.MaxVehicleSkinLen ?
            (int)EnmTextCode.EnmTextVehicleSkinFull :
            0;
    }

    public SCVehicleSkinAddNotify UnlockSkin(uint skin, EnmItemReason reason)
    {
        var code = CheckSkin(skin);
        if (code != 0) throw new InvalidOperationException($"Vehicle skin {skin} cannot be unlocked: {code}");

        _state = _state with { Skins = _state.Skins.Append(skin).Order().ToArray() };
        var vehicle = _state.Owned.FirstOrDefault(row => row.Id == assets.Skin(skin)!.VehicleType);
        return new SCVehicleSkinAddNotify { Uid = vehicle?.Uid ?? 0, NewSkinId = checked((int)skin), Reason = reason };
    }

    public void Load(VehicleState? saved, GuidManager guid)
    {
        var state = saved ?? new();

        if (state.Owned.Count > (int)EnmSizeLimit.MaxVehicleLen || state.Owned.Any(row => row.Uid == 0 || !assets.Exists(row.Id))
                                                                || state.Owned.Select(row => row.Id).Distinct().Count() != state.Owned.Count
                                                                || state.Owned.Select(row => row.Uid).Distinct().Count() != state.Owned.Count
                                                                || state.Skins.Distinct().Count() != state.Skins.Count ||
                                                                state.Skins.Any(id => assets.Skin(id) is null)
                                                                || state.Skins.GroupBy(id => assets.Skin(id)!.VehicleType).Any(group =>
                                                                    group.Count() > (int)EnmSizeLimit.MaxVehicleSkinLen)
                                                                || !state.Initialized && (state.Owned.Count != 0 || state.Skins.Count != 0 ||
                                                                                          state.EquippedUid != 0 || state.EquippedSkin != 0))
            throw new InvalidDataException("Invalid saved vehicle data");

        if (state.Initialized &&
            (!state.Owned.Any(row => row.Uid == state.EquippedUid && row.Id == assets.Skin(state.EquippedSkin)?.VehicleType)
             || !state.Skins.Contains(state.EquippedSkin))) throw new InvalidDataException("Invalid equipped vehicle");

        _state = state;
        foreach (var row in state.Owned) guid.Adopt(row.Uid);
        AcceptLoadedState();
    }
}
