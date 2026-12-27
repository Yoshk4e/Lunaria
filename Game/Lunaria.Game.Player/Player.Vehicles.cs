using Lunaria.Game.Resources;
using Lunaria.Game.Player.Managers;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCVehicleDataRsp VehicleData()
    {
        Vehicles.Initialize(Guid);
        return Vehicles.Query();
    }

    public SCVehicleChangeRsp ChangeVehicle(ulong uid, int skin)
    {
        Vehicles.Initialize(Guid);
        return Vehicles.Change(uid, skin);
    }

    public SCVehicleHorseParamRsp VehicleHorseParams() => new() {
        Result = 0,
        // Lua consumes this native skill parameter as HMS_GroundStaminaSprintCost_Level, not a percentage.
        Butler = new ButlerHorseParam
            { RidingCostReduceRatio = Butlers.Scalar(Resources.Tables.ButlerSkillEffect.HorseRidingCostReduce, Houses.IsOwned) }
    };

    private int CheckVehicleSkinItem(uint item)
    {
        Vehicles.Initialize(Guid);
        return assets.Items.Get(item)?.Param is [var skin] ? Vehicles.CheckSkin(skin) : (int)EnmTextCode.EnmTextWrongParam;
    }

    private void UnlockVehicleSkinItem(uint item, EnmItemReason reason)
    {
        var skin = assets.Items.Get(item)!.Param[0];
        _changes.Add(Vehicles.UnlockSkin(skin, reason));
        RedPoints.Add((uint)ServerRedPoint.VehicleSkinNew, [skin]);
        RefreshGlobalUnlocks();
    }
}
