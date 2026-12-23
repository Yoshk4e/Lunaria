using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BattlePassState(uint Level, uint Exp, uint AwardLevel);

public sealed partial class BattlePassManager(GameData assets, TimeProvider? timeProvider = null) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Player.BattlePass");

    private readonly TrackedSortedDictionary<uint, BattlePassState> __tracked_passes = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, BattlePassState> _passes { get; }

    public IReadOnlyDictionary<uint, BattlePassState> Passes => _passes;

    public void Load(IEnumerable<(uint PassId, uint Level, uint Exp, uint AwardLevel)> persisted)
    {
        _passes.Clear();

        foreach (var row in persisted)
        {
            var maxLevel = assets.BattlePasses.MaxLevel(row.PassId);
            var expNeed = row.Level < maxLevel ? assets.BattlePasses.ExpNeed(row.PassId, row.Level + 1) : 0;

            if (!Exists(row.PassId) || _passes.ContainsKey(row.PassId) || row.Level > maxLevel || row.AwardLevel > row.Level
                || (row.Level == maxLevel ? row.Exp != 0 : expNeed == 0 || row.Exp >= expNeed))
                throw new InvalidDataException($"Invalid saved battle pass {row.PassId}");

            _passes[row.PassId] = new BattlePassState(row.Level, row.Exp, row.AwardLevel);
        }

        AcceptLoadedState();
    }

    public SCBattlePassData ToBattlePassData(IReadOnlyList<uint> passIds)
    {
        var data = new SCBattlePassData { Result = 0 };

        if (passIds.Count > (int)EnmSizeLimit.MaxBattlePassLen)
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        foreach (var passId in passIds.Distinct())
        {
            if (!Exists(passId)) data.Result = (int)EnmTextCode.EnmTextBattlePassNotExist;
            else data.Datas.Add(ToCmdOne(passId, StateOf(passId)));
        }
        return data;
    }

    public CmdOneBattelPassData? NotificationOf(uint passId)
    {
        if (!_passes.TryGetValue(passId, out var state))
            return null;

        return ToCmdOne(passId, state);
    }

    public (bool Changed, CmdOneBattelPassData Data) AddExp(uint passId, uint exp)
    {
        var state = StateOf(passId);
        if (CheckOpen(passId) != 0 || exp == 0) return (false, ToCmdOne(passId, state));

        var maxLevel = assets.BattlePasses.MaxLevel(passId);
        var level = state.Level;
        var remaining = (ulong)state.Exp + exp;

        // expNeed is the XP cost to advance from this level.
        var cost = assets.BattlePasses.ExpNeed(passId, level + 1);

        while (level < maxLevel && remaining >= cost)
        {
            remaining -= cost;
            level++;
            cost = assets.BattlePasses.ExpNeed(passId, level + 1);
        }

        if (level >= maxLevel)
            remaining = 0;

        if (level == state.Level && remaining == state.Exp)
            return (false, ToCmdOne(passId, state));

        state = new BattlePassState(level, (uint)Math.Min(uint.MaxValue, remaining), state.AwardLevel);
        _passes[passId] = state;

        Log.Stage("battle pass {PassId} gained {AddedExp} experience, level {Level}, remaining experience {RemainingExp}", passId, exp,
            state.Level, state.Exp);
        return (true, ToCmdOne(passId, state));
    }

    public IReadOnlyList<uint> ClaimableLevels(uint passId)
    {
        if (!Exists(passId)) return [];

        var state = StateOf(passId);
        var first = state.AwardLevel + 1;

        return [
            .. Enumerable.Range((int)first, (int)Math.Max(val1: 0, (long)state.Level - first + 1))
                .Select(level => (uint)level)
        ];
    }

    public void MarkAwardClaimed(uint passId, uint awardLevel)
    {
        if (!Exists(passId)) return;

        var state = _passes.GetValueOrDefault(passId) ?? new BattlePassState(0, 0, 0);

        if (awardLevel <= state.AwardLevel || awardLevel > state.Level)
            return;

        _passes[passId] = state with { AwardLevel = awardLevel };

        Log.Stage("battle pass {PassId} reward claims advanced from level {PreviousLevel} through {AwardLevel}", passId, state.AwardLevel,
            awardLevel);
    }

    public IReadOnlyList<ItemGrant> AwardOf(uint passId, uint level) =>
        assets.BattlePasses.Award(passId, level);

    public bool Exists(uint passId) => assets.BattlePasses.Exists(passId);

    public int CheckOpen(uint passId) => !Exists(passId) ? (int)EnmTextCode.EnmTextBattlePassNotExist
        : assets.BattlePasses.ActiveAt(passId, (timeProvider ?? TimeProvider.System).GetUtcNow()) ? 0
        : (int)EnmTextCode.EnmTextBattlePassNotOpen;

    public uint TotalExperience(uint passId)
    {
        var state = StateOf(passId);

        return checked(state.Exp + (uint)Enumerable.Range(1, checked((int)state.Level))
            .Sum(level => (long)assets.BattlePasses.ExpNeed(passId, (uint)level)));
    }

    private BattlePassState StateOf(uint passId)
    {
        if (!Exists(passId)) throw new ArgumentOutOfRangeException(nameof(passId), passId, "Unknown battle pass");

        if (_passes.TryGetValue(passId, out var state))
            return state;

        uint level = 0;
        while (level < assets.BattlePasses.MaxLevel(passId) && assets.BattlePasses.ExpNeed(passId, level + 1) == 0) level++;
        state = new BattlePassState(Level: level, Exp: 0, AwardLevel: 0);

        _passes[passId] = state;
        return state;
    }

    private static CmdOneBattelPassData ToCmdOne(uint passId, BattlePassState state) => new() {
        Id = passId,
        Level = state.Level,
        Exp = state.Exp,
        AwardLv = state.AwardLevel
    };
}
