using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    public SCWantedWPSwitchQueryRsp QuerySwitches() => new() { Switches = { DescribeSwitches() } };

    public SCWantedWPSwitchSetRsp SetSwitch(uint id, WantedSwitchValue value)
    {
        if (assets.WantedShops.Switches.FirstOrDefault(row => row.Id == id) is not { } definition)
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs, Id = id };

        var current = SwitchValue(definition);
        if (!Enum.IsDefined(value))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs, Id = id, Value = (uint)current };

        if (value != current)
            Progress = Progress with { Switches = new Dictionary<uint, WantedSwitchValue>(Progress.Switches) { [id] = value } };

        return new() { Id = id, Value = (uint)value };
    }

    private IEnumerable<CmdWantedSwitch> DescribeSwitches() => assets.WantedShops.Switches.Select(row => new CmdWantedSwitch {
        Id = row.Id,
        Value = (uint)SwitchValue(row)
    });

    private WantedSwitchValue SwitchValue(PWPSwitch definition) =>
        Progress.Switches.GetValueOrDefault(definition.Id, definition.DefaultValue);
}
