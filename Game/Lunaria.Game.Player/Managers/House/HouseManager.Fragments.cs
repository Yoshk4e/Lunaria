using Msg;

namespace Lunaria.Game.Player.Managers;

public readonly record struct HouseFragmentReward(uint FragmentId, uint Count, uint UnlockedHouseId);

public sealed partial class HouseManager
{
    public bool HasCompletedFragment(uint house) =>
        assets.HouseDispatch.FragmentForHouse(house) is { } fragment
        && _system.Fragments.GetValueOrDefault(fragment.Id) >= fragment.LimitNum;

    public HouseFragmentReward AddFragment(uint id, uint count)
    {
        if (assets.HouseDispatch.Fragment(id) is not { } fragment) return default;

        var current = _system.Fragments.GetValueOrDefault(id);
        var received = Math.Min(count, fragment.LimitNum - current);
        if (received == 0) return default;

        var total = current + received;
        var fragments = new Dictionary<uint, uint>(_system.Fragments) { [id] = total };
        _system = _system with { Fragments = fragments };

        if (total != fragment.LimitNum || State(fragment.HouseId) != EnmHouseState.Invalid)
            return new(id, received, 0);

        _houses[fragment.HouseId] = new(fragment.HouseId, EnmHouseState.Unlocked, 0, 0, 0);
        return new(id, received, fragment.HouseId);
    }
}
