using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class FunctionDisableAssets
{
    private readonly FrozenSet<SystemFunction> _disabled;
    private readonly uint[] _systemIds;

    public FunctionDisableAssets(IEnumerable<CSystemIDTable> systems, IEnumerable<SystemFunction> disabled)
    {
        _disabled = disabled.ToFrozenSet();

        if (_disabled.Count > (int)EnmSizeLimit.MaxFunctionDisableSystemLen)
            throw new ResourceException("gameplay-policy.json", "disabledSystems exceeds the native system-list limit");

        var registered = systems.Select(row => row.SystemFunctionType).ToHashSet();

        foreach (var system in _disabled)
        {
            if (!Enum.IsDefined(system) || !registered.Contains((uint)system))
                throw new ResourceException("gameplay-policy.json",
                    $"disabled system {system} ({(uint)system}) is not registered in C_SystemIDTable");
        }
        _systemIds = _disabled.Select(system => (uint)system).Order().ToArray();
    }

    public bool IsDisabled(SystemFunction system) => _disabled.Contains(system);

    public SCDisableFunctionList Query() => new() {
        Result = 0,
        SystemIdList = { _systemIds }
    };
}
