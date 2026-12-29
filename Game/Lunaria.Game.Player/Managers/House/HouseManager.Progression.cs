using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class HouseManager
{
    public void AddExperience(ulong amount) => _system = _system with { Experience = checked(_system.Experience + amount) };

    public int CheckSystemUpgrade()
    {
        if (_system.Level >= assets.Houses.MaxSystemLevel) return (int)EnmTextCode.EnmTextHouseLevelMax;

        var required = assets.Houses.Grade(_system.Level)!.HouseExp;
        return _system.Experience < required ? (int)EnmTextCode.EnmTextItemNotEnough : 0;
    }

    public int UpgradeSystem()
    {
        var code = CheckSystemUpgrade();
        if (code != 0) return code;
        var required = assets.Houses.Grade(_system.Level)!.HouseExp;
        _system = _system with { Level = _system.Level + 1, Experience = _system.Experience - required };
        return 0;
    }

    public HouseSysInfo ToSystemInfo()
    {
        RefreshTargets();
        var attributes = Attributes();

        return new HouseSysInfo {
            Level = _system.Level, Exp = _system.Experience, CurTargetGroup = _system.TargetGroup,
            AttrFame = attributes.Fame, AttrPositive = attributes.Positive, AttrPassenger = attributes.Passenger,
            LastClaimTime = _system.LastClaimTime, AccIncome = _system.AccumulatedIncome,
            CompletedTargetList = { _system.CompletedTargets },
            FragmentList = { _system.Fragments.OrderBy(pair => pair.Key)
                .Select(pair => new FragmentEntryInfo { FragId = pair.Key, Count = pair.Value }) }
        };
    }

    private void RefreshTargets()
    {
        var completed = _system.CompletedTargets.ToHashSet();

        foreach (var target in assets.Houses.Targets(_system.TargetGroup))
        {
            if (TargetComplete(target)) completed.Add(target.Id);
        }

        if (completed.Count != _system.CompletedTargets.Count)
            _system = _system with { CompletedTargets = completed.Order().ToArray() };
        var groups = _system.CompletedGroups.ToHashSet();

        foreach (var group in assets.Houses.IndependentTargetGroups.Append(_system.TargetGroup).Where(group => group != 0))
            if (assets.Houses.Targets(group).All(TargetComplete))
                groups.Add(group);

        if (groups.Count != _system.CompletedGroups.Count)
            _system = _system with { CompletedGroups = groups.Order().ToArray() };
    }

    private bool TargetComplete(PHouseTargetTable target)
    {
        var aim = target.TargetType is HouseTargetType.BuyHouse or HouseTargetType.DispatchHouse ? 1u : target.TargetParam;
        return TargetValue(target) is { } value && Compare(value, aim, target.CompareType);
    }

    public bool TargetGroupComplete(uint group)
    {
        RefreshTargets();
        return _system.CompletedGroups.Contains(group);
    }

    private ulong? TargetValue(PHouseTargetTable target) => target.TargetType switch {
        HouseTargetType.Fame => Attributes().Fame,
        HouseTargetType.Revenue => _system.AccumulatedIncome,
        HouseTargetType.BuyHouse => IsOwned(target.TargetParam) ? 1ul : 0ul,
        HouseTargetType.UpgradeHouse => target.CondParam <= uint.MaxValue ? _houses.GetValueOrDefault((uint)target.CondParam)?.Level ?? 0 : 0,
        HouseTargetType.RegionalPurchase => RegionalPurchase(target.CondParam),
        HouseTargetType.DispatchHouse => _houses.GetValueOrDefault(target.TargetParam)?.Characters.Count > 0 ? 1ul : 0ul,
        _ => throw new InvalidOperationException($"Unsupported house target {target.Id}: {target.TargetType}")
    };

    private ulong RegionalPurchase(ulong map)
    {
        var houses = assets.Houses.RegionalHouses(map);
        return houses.Count == 0 ? 0 : (ulong)houses.Count(IsOwned) * 100 / (ulong)houses.Count;
    }

    private static bool Compare(ulong value, uint target, HouseComparison comparison) => comparison switch {
        HouseComparison.Equal => value == target,
        HouseComparison.Greater => value > target,
        HouseComparison.GreaterEqual => value >= target,
        HouseComparison.Less => value < target,
        HouseComparison.LessEqual => value <= target,
        _ => throw new InvalidOperationException($"Invalid house comparison {comparison}")
    };

    public int CheckTargetReward()
    {
        RefreshTargets();
        if (_system.TargetGroup == 0) return (int)EnmTextCode.EnmTextHouseTargetGroupAlreadyClaimed;

        return assets.Houses.Targets(_system.TargetGroup).All(target => _system.CompletedTargets.Contains(target.Id)) ?
            0 :
            (int)EnmTextCode.EnmTextHouseTargetGroupNotFinished;
    }

    public IReadOnlyList<ItemGrant> TargetRewards() => assets.Houses.Rewards(_system.TargetGroup);

    public void MarkTargetClaimed() => _system = _system with {
        TargetGroup = assets.Houses.NextTargetGroup(_system.TargetGroup),
        CompletedTargets = []
    };
}
