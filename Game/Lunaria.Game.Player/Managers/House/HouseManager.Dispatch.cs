using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HouseCharacter(uint Id, uint Level, uint Identity, uint Element);
public sealed record HouseOutputTimer(ulong CharacterUid, uint EffectId, long LastAttemptTime, long LastRewardTime);

public sealed partial class HouseManager
{
    [Untracked] public Func<ulong, HouseCharacter?> Character { get; set; } = _ => null;

    public int CheckDispatch(uint houseId, IReadOnlyList<ulong> characters)
    {
        if (!_houses.TryGetValue(houseId, out var state) || state.State != EnmHouseState.Open)
            return (int)EnmTextCode.EnmTextHouseNotOpen;
        if (assets.HouseDispatch.Get(houseId) is not {} rule) return (int)EnmTextCode.EnmTextHouseCantDispatch;

        var slots = rule.SlotNum;
        var house = assets.Houses.Get(houseId)!;

        if (house.HouseType == HouseType.Intel)
            slots = Math.Min(slots, (uint)((_system.IntelLevel >= house.Slot1CountLevel ? 1 : 0)
                                           + (_system.IntelLevel >= house.Slot2CountLevel ? 1 : 0)));

        if (characters.Count == 0 || characters.Count > slots || characters.Distinct().Count() != characters.Count)
            return (int)EnmTextCode.EnmTextWrongParam;
        if (characters.Any(id => Character(id) is null)) return (int)EnmTextCode.EnmTextHouseInvalidCharuid;

        if (_houses.Values.Any(other => other.HouseId != houseId && other.Characters.Intersect(characters).Any()))
            return (int)EnmTextCode.EnmTextCharacterAlreadyDispatched;

        // The client counts only landmarks against the assistance cap.
        if (house.HouseType == HouseType.Landmark && state.Characters.Count == 0 &&
            _houses.Values.Count(other => other.Characters.Count > 0 && assets.Houses.Get(other.HouseId)!.HouseType == HouseType.Landmark)
            >= assets.Houses.Grade(_system.Level)!.DispatchLimit)
            return (int)EnmTextCode.EnmTextHouseDispatchBuildingLimit;

        if (!MeetsCharacterRequirements(rule.DispatchIdentity, characters, character => character.Identity))
            return (int)EnmTextCode.EnmTextCharacterIdentityInvalid;

        return MeetsCharacterRequirements(rule.DispatchElement, characters, character => character.Element) ?
            0 :
            (int)EnmTextCode.EnmTextCharacterElementInvalid;
    }

    private bool MeetsCharacterRequirements(
        IEnumerable<string> requirements,
        IEnumerable<ulong> characters,
        Func<HouseCharacter, uint> selector
    )
    {
        var values = characters.Select(id => selector(Character(id)!)).ToArray();

        return requirements.All(value => {
            var parts = value.Split('=');

            return parts.Length == 2 && uint.TryParse(parts[0], out var id) && uint.TryParse(parts[1], out var count)
                   && values.Count(value => value == id) >= count;
        });
    }

    public HouseInfo Dispatch(uint id, IReadOnlyList<ulong> characters, DateTimeOffset now)
    {
        var state = _houses[id];
        var time = Math.Max(state.DispatchTime, now.ToUnixTimeSeconds());

        var timers = characters.SelectMany(uid => {
            var character = Character(uid)!;

            return assets.HouseDispatch.TimedOutputs(assets.Houses.Get(id)!, character.Id, character.Level)
                .Select(output => state.OutputTimers.FirstOrDefault(timer => timer.CharacterUid == uid && timer.EffectId == output.EffectId)
                                  ?? new HouseOutputTimer(uid, output.EffectId, time, time));
        }).ToArray();
        _houses[id] = state with { Characters = characters.ToArray(), DispatchTime = time, OutputTimers = timers };
        RefreshIncomeRate(id, now);
        RefreshTargets();
        return ToHouseInfo(_houses[id], now);
    }

    public HouseInfo? ExitDispatch(uint id, DateTimeOffset now)
    {
        if (!_houses.TryGetValue(id, out var state) || state.Characters.Count == 0) return null;

        RefreshTargets();
        _houses[id] = state with { Characters = [], DispatchTime = 0, OutputTimers = [] };
        RefreshIncomeRate(id, now);
        return ToHouseInfo(_houses[id], now);
    }

    private IReadOnlyList<PHouseDispatchEffectTable> DispatchEffects(HouseState state) => state.Characters
        .Select(Character).OfType<HouseCharacter>()
        .SelectMany(character => assets.HouseDispatch.CharacterEffects(state.HouseId, character.Id, character.Level)).ToArray();

    private IReadOnlyList<uint> PropertyValues(HouseState state)
    {
        var values = assets.Houses.Attributes(state.HouseId, state.Level).ToArray();
        var effects = DispatchEffects(state);

        return Enumerable.Range(0, 3).Select(index => checked(values.ElementAtOrDefault(index)
                                                              + (uint)effects.Sum(effect =>
                                                                  (long)effect.AttributeIncrease.ElementAtOrDefault(index)))).ToArray();
    }

    private bool RefreshIncomeRate(uint id, DateTimeOffset now)
    {
        var state = _houses[id];

        var rate = checked(assets.Houses.IncomePerMinute(id, state.Level) +
                           (uint)DispatchEffects(state).Sum(effect => effect.MoneyIncreasePerMin));

        if (rate != state.IncomePerMinute)
        {
            _houses[id] = state with {
                IncomeUnits = AccruedUnits(state, now),
                IncomePerMinute = rate,
                IncomeAnchor = Math.Max(state.IncomeAnchor, now.ToUnixTimeSeconds())
            };
            return true;
        }
        return false;
    }

    public int CheckDispatchReward(uint id, DateTimeOffset now)
    {
        if (!_houses.TryGetValue(id, out var state) || state.Characters.Count == 0) return (int)EnmTextCode.EnmTextHouseNoDispatchChar;

        var rule = assets.HouseDispatch.Get(id)!;

        return rule.DispatchTime > 0 && now.ToUnixTimeSeconds() >= state.DispatchTime + rule.DispatchTime ?
            0 :
            (int)EnmTextCode.EnmTextHouseDispatchCharCantClaim;
    }

    public IReadOnlyList<ItemGrant> DispatchRewards(uint id) => assets.HouseDispatch.DispatchRewards(id);

    public IReadOnlyList<ItemGrant> DispatchExtraRewards(uint id) => DispatchEffects(_houses[id])
        .SelectMany(effect => effect.Rewards.Select(value => {
            var parts = value.Split('=');
            return new ItemGrant(uint.Parse(parts[0]), uint.Parse(parts[1]));
        })).ToArray();

    private static IReadOnlyList<IntelTimedOutputCharInfo> TimedOutputData(HouseState state) => state.OutputTimers
        .GroupBy(timer => timer.CharacterUid).Select(group => new IntelTimedOutputCharInfo {
            CharUid = group.Key, HouseId = state.HouseId,
            EffectList = {
                group.Select(timer => new IntelTimedOutputEffectInfo { EffectId = timer.EffectId, LastRewardTime = timer.LastRewardTime })
            }
        }).ToArray();
}
