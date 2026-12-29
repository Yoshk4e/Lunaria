using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HouseState(uint HouseId, EnmHouseState State, uint Level, long IncomeAnchor, ulong IncomeUnits)
{
    public uint IncomePerMinute { get; init; }
    public IReadOnlyList<ulong> Characters { get; init; } = [];
    public long DispatchTime { get; init; }
    public long IntelAnchor { get; init; }
    public uint IntelPending { get; init; }
    public IReadOnlyList<ItemGrant> TimedItems { get; init; } = [];
    public IReadOnlyList<HouseOutputTimer> OutputTimers { get; init; } = [];
}

public sealed record HouseSystemState(uint Level, ulong Experience, uint TargetGroup, long LastClaimTime, ulong AccumulatedIncome)
{
    public IReadOnlyList<uint> CompletedTargets { get; init; } = [];
    public IReadOnlyList<uint> CompletedGroups { get; init; } = [];
    public uint IntelLevel { get; init; } = 1;
    public ulong IntelExperience { get; init; }
    public long LastIntelClaimTime { get; init; }
    public IReadOnlyDictionary<uint, uint> Fragments { get; init; } = new Dictionary<uint, uint>();
}

public sealed record HouseAttributes(uint Fame, uint Positive, uint Passenger)
{
    public bool Meets(IReadOnlyList<uint> required) => Fame >= required.ElementAtOrDefault(0)
                                                       && Positive >= required.ElementAtOrDefault(1) &&
                                                       Passenger >= required.ElementAtOrDefault(2);
}

public sealed partial class HouseManager(GameData assets) : TrackedObject
{
    [Untracked] public Func<uint, HouseInteriorResidentInfo>? InteriorResidents { get; set; }
    public const MoneyType HouseCurrency = MoneyType.HouseCoins;
    private readonly TrackedSortedDictionary<uint, HouseState> __tracked_houses = [];
    [Tracked] private partial TrackedSortedDictionary<uint, HouseState> _houses { get; }
    private HouseSystemState __tracked_system = new(1, 0, assets.Houses.FirstTargetGroup, 0, 0);
    [Tracked] private partial HouseSystemState _system { get; set; }

    public IReadOnlyDictionary<uint, HouseState> Houses => _houses;
    public HouseSystemState System => _system;
    public int OwnedCount => _houses.Values.Count(state => IsOwned(state.HouseId));
    public bool IsOwned(uint id) => _houses.TryGetValue(id, out var state) && state.State is EnmHouseState.Purchased or EnmHouseState.Open;

    public EnmHouseState State(uint id) => _houses.TryGetValue(id, out var state) ? state.State
        : assets.Houses.Get(id)?.DefaultUnlock == true ? EnmHouseState.Unlocked : EnmHouseState.Invalid;

    public void Load(IEnumerable<HouseState> houses, HouseSystemState? system)
    {
        _houses.Clear();

        foreach (var state in houses)
        {
            var row = assets.Houses.Get(state.HouseId);

            if (row is null || !Enum.IsDefined(state.State) || state.IncomeAnchor < 0
                || (state.State is EnmHouseState.Open or EnmHouseState.Purchased &&
                    (state.Level == 0 || state.Level > Math.Max(1, assets.Houses.MaxLevel(row.LevelGroup)))))
                throw new InvalidDataException($"Invalid saved house {state.HouseId}");

            if (state.Characters.Distinct().Count() != state.Characters.Count || state.Characters.Contains(0ul)
                                                                              || state.DispatchTime < 0 || state.IntelAnchor < 0
                                                                              || state.OutputTimers.Any(timer =>
                                                                                  !state.Characters.Contains(timer.CharacterUid)
                                                                                  || timer.LastRewardTime < 0 ||
                                                                                  timer.LastAttemptTime < timer.LastRewardTime)
                                                                              || state.OutputTimers.Select(timer =>
                                                                                  (timer.CharacterUid, timer.EffectId)).Distinct().Count() !=
                                                                              state.OutputTimers.Count)
                throw new InvalidDataException($"Invalid saved dispatch for house {state.HouseId}");

            _houses.Add(state.HouseId, state);
        }
        _system = system ?? new(1, 0, assets.Houses.FirstTargetGroup, 0, 0);

        if (_system.Level == 0 || _system.Level > assets.Houses.MaxSystemLevel || _system.LastClaimTime < 0
            || (_system.TargetGroup != 0 && assets.Houses.Targets(_system.TargetGroup).Count == 0)
            || assets.HouseDispatch.IntelLevel(_system.IntelLevel) is null || _system.LastIntelClaimTime < 0
            || _system.Fragments.Any(pair => assets.HouseDispatch.Fragment(pair.Key) is not { } fragment || pair.Value > fragment.LimitNum)
            || _houses.Values.SelectMany(state => state.Characters).Distinct().Count() != _houses.Values.Sum(state => state.Characters.Count))
            throw new InvalidDataException("Invalid saved housing system state");

        AcceptLoadedState();
    }

    public HouseInfo? Unlock(uint id, Func<uint, bool> conditionMet)
    {
        if (assets.Houses.Get(id) is not {} row || State(id) != EnmHouseState.Invalid
                                                || !conditionMet(assets.Houses.Client(id)?.ConditionId ?? 0) ||
                                                !conditionMet(row.UnlockCondition)) return null;

        _houses[id] = new(id, EnmHouseState.Unlocked, 0, 0, 0);
        return ToHouseInfo(_houses[id], DateTimeOffset.UnixEpoch);
    }

    public int CheckBuy(uint id)
    {
        if (assets.Houses.Get(id) is not {} house) return (int)EnmTextCode.EnmTextHouseNotExist;
        if (State(id) == EnmHouseState.Invalid) return (int)EnmTextCode.EnmTextHouseNotUnlock;
        if (State(id) == EnmHouseState.Open) return (int)EnmTextCode.EnmTextHouseAlreadyOwn;

        return Attributes().Meets(house.AttrRequired) ? 0 : (int)EnmTextCode.EnmTextHouseAttrNotEnough;
    }

    public HouseInfo MarkBought(uint id, DateTimeOffset now)
    {
        var anchor = Math.Max(now.ToUnixTimeSeconds(), _system.LastClaimTime);

        // Opening is now part of CS_BUY_HOUSE_REQ; its reply starts the client cinematic.
        _houses[id] = new(id, EnmHouseState.Open, 1, anchor, 0) {
            IncomePerMinute = assets.Houses.IncomePerMinute(id, 1), IntelAnchor = anchor
        };
        if (_system.LastClaimTime == 0) _system = _system with { LastClaimTime = anchor };
        return ToHouseInfo(_houses[id], now);
    }

    public int CheckUpgrade(uint id)
    {
        if (!_houses.TryGetValue(id, out var state) || state.State != EnmHouseState.Open)
            return (int)EnmTextCode.EnmTextHouseNotOpen;

        var house = assets.Houses.Get(id)!;
        if (house.LevelGroup == 0) return (int)EnmTextCode.EnmTextHouseSurroundCannotUpgrade;

        var next = assets.Houses.Level(house.LevelGroup, state.Level + 1);
        if (next is null) return (int)EnmTextCode.EnmTextHouseLevelMax;
        if (_system.Level < next.RequiredLevel) return (int)EnmTextCode.EnmTextHouseSysLevelNotEnough;

        return Attributes().Meets(next.NeedAttribute) ? 0 : (int)EnmTextCode.EnmTextHouseAttrNotEnough;
    }

    public uint UpgradeCost(uint id) => assets.Houses.Level(assets.Houses.Get(id)!.LevelGroup, _houses[id].Level)!.UpgradeCost;

    public HouseInfo MarkUpgraded(uint id, DateTimeOffset now)
    {
        var state = _houses[id];

        _houses[id] = state with {
            Level = state.Level + 1,
            IncomeUnits = AccruedUnits(state, now),
            IncomeAnchor = Math.Max(state.IncomeAnchor, now.ToUnixTimeSeconds())
        };
        RefreshIncomeRate(id, now);
        return ToHouseInfo(_houses[id], now);
    }

    public HouseAttributes Attributes()
    {
        ulong fame = 0, positive = 0, passenger = 0;

        foreach (var house in _houses.Values.Where(house => house.State == EnmHouseState.Open))
        {
            var attributes = PropertyValues(house);
            fame += attributes.ElementAtOrDefault(0);
            positive += attributes.ElementAtOrDefault(1);
            passenger += attributes.ElementAtOrDefault(2);
        }
        return new(checked((uint)fame), checked((uint)positive), checked((uint)passenger));
    }

    public IReadOnlyList<HouseInfo> ToHouseInfoList(DateTimeOffset now) => assets.Houses.All.OrderBy(row => row.Id)
        .Select(row => ToHouseInfo(_houses.GetValueOrDefault(row.Id) ?? new(row.Id, State(row.Id), 0, 0, 0), now)).ToArray();

    private HouseInfo ToHouseInfo(HouseState state, DateTimeOffset now)
    {
        var attributes = state.State == EnmHouseState.Open ? PropertyValues(state) : [];

        var info = new HouseInfo {
            HouseId = state.HouseId, State = state.State, Level = state.Level,
            AttrFame = attributes.ElementAtOrDefault(0), AttrPositive = attributes.ElementAtOrDefault(1),
            AttrPassenger = attributes.ElementAtOrDefault(2), Income = AccruedIncome(state.HouseId, now),
            LastSettleTime = state.State == EnmHouseState.Open ? Math.Max(state.IncomeAnchor, now.ToUnixTimeSeconds()) : 0,
            IncomePerMinute = state.IncomePerMinute,
            CharUid = { state.Characters }, DispatchTime = state.DispatchTime,
            IntelIncomePerMinute = state.State == EnmHouseState.Open ? assets.Houses.Get(state.HouseId)!.BasicOutput : 0,
            IntelPendingIncome = state.IntelPending, IntelLastSettleTime = state.IntelAnchor,
            TimedItemPendingList = { state.TimedItems.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) },
            TimedOutputCharList = { TimedOutputData(state) }
        };

        if (assets.Houses.Get(state.HouseId)!.HouseType == HouseType.Interior)
            info.InteriorResidentInfo = InteriorResidents?.Invoke(state.HouseId) ?? new HouseInteriorResidentInfo { HouseId = state.HouseId };
        return info;
    }
}
