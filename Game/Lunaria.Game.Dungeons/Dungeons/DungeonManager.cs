using Lunaria.Common.Tracking;
using Lunaria.Common;
using System.Globalization;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Dungeons;

public sealed record DungeonTypeState(uint TypeId, uint UsedDay, uint UsedWeek, DateTimeOffset Anchor);
public sealed record HordeState(uint HordeId, uint KillCount, uint StarAward);

public sealed partial class DungeonManager(GameData assets, GuidManager ids) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Dungeons");

    private readonly TrackedSortedDictionary<ulong, uint> __tracked_finishes = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, uint> _finishes { get; }
    private readonly TrackedSortedDictionary<uint, HordeState> __tracked_hordes = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, HordeState> _hordes { get; }
    private readonly TrackedDictionary<uint, DungeonTypeState> __tracked_types = [];
    [Tracked]
    private partial TrackedDictionary<uint, DungeonTypeState> _types { get; }

    private DungeonRun? __tracked_current;
    [Tracked]
    private partial DungeonRun? _current { get; set; }

    public IReadOnlyDictionary<ulong, uint> Finishes => _finishes;

    public IReadOnlyDictionary<uint, DungeonTypeState> Types => _types;

    public IReadOnlyDictionary<uint, HordeState> Hordes => _hordes;

    public DungeonRun? Current => _current;

    [Untracked]
    public Func<uint, bool> IsConditionMet { get; set; } = id => id == 0;
    [Untracked] public Func<uint, uint> ExtraWeeklyAttempts { get; set; } = _ => 0;

    public void Load(
        IEnumerable<(ulong DungeonId, uint Count)> finishes,
        IEnumerable<(uint TypeId, uint UsedDay, uint UsedWeek, long AnchorUnix)> types,
        IEnumerable<(uint HordeId, uint KillCount, uint StarAward)> hordes,
        DungeonRun? current,
        IEnumerable<DungeonRewardSelection> selections,
        IEnumerable<uint> unlockedGroups,
        DateTimeOffset now,
        HordeSettlementReceipt? hordeSettlement = null
    )
    {
        _finishes.Clear();
        _types.Clear();
        _hordes.Clear();
        _current = null;
        _selections.Clear();
        _unlockedGroups.Clear();
        _pending.Clear();
        _lastRun = null;
        _lastVictory = false;
        _groupsQueried = false;
        _reportedGroups.Clear();
        LastHordeSettlement = current is null && hordeSettlement is { } receipt && !receipt.Reply.IsDefaultOrEmpty
            && HordeOf(receipt.DungeonId) is not null
            ? receipt : null;

        foreach (var (dungeonId, count) in finishes)
        {
            if (assets.Dungeons.Dungeon(dungeonId) is not null)
                _finishes[dungeonId] = count;
        }

        foreach (var (typeId, usedDay, usedWeek, anchorUnix) in types)
        {
            if (assets.Dungeons.TypeInstance(typeId) is null)
                continue;

            _types[typeId] = new DungeonTypeState(typeId, usedDay, usedWeek, DateTimeOffset.FromUnixTimeSeconds(anchorUnix));
            RollOver(_types[typeId], now);
        }

        foreach (var (hordeId, killCount, starAward) in hordes)
        {
            if (HordeOf(hordeId) is not null)
                _hordes[hordeId] = new HordeState(hordeId, killCount, starAward);
        }

        if (current is {} run)
        {
            if (assets.Dungeons.Dungeon(run.DungeonId) is null || run.PlayId == 0
                                                               || CheckSelection(run.DungeonId, run.SelectDropId, run.ContinuousTimes, now,
                                                                   checkAttempts: false) != 0
                                                               || !assets.Dungeons.Dungeon(run.DungeonId)!.BattleId.Contains(run.BattleId)
                                                               || run.LastCompletedBattle != 0 &&
                                                               !assets.Dungeons.Dungeon(run.DungeonId)!.BattleId.Contains(
                                                                   run.LastCompletedBattle))
                throw new InvalidDataException("Invalid saved dungeon run.");

            _current = run;
            ids.Adopt(run.PlayId);
        }

        foreach (var selection in selections)
        {
            if (CheckSelection(selection.DungeonId, selection.SelectDropId, selection.ContinuousTimes, now, checkAttempts: false) != 0)
                throw new InvalidDataException($"Invalid saved dungeon reward selection {selection.DungeonId}.");

            _selections[selection.DungeonId] = selection;
        }

        foreach (var group in unlockedGroups)
        {
            if (assets.Dungeons.Group(group) is null) throw new InvalidDataException($"Unknown saved dungeon group {group}.");

            _unlockedGroups.Add(group);
        }

        AcceptLoadedState();
    }

    public (uint CountDay, uint CountWeek) RemainingAttempts(uint typeId, DateTimeOffset now)
    {
        var type = assets.Dungeons.TypeInstance(typeId);

        if (type is null)
            return (0, 0);

        var state = StateOf(typeId, now);

        return type.LimitType switch {
            DungeonLimit.Day => (state.UsedDay >= type.LimitParam ? 0 : type.LimitParam - state.UsedDay, 0u),
            DungeonLimit.Week => (0u, RemainingWeeklyAttempts(type, state.UsedWeek)),
            _ => (0, 0)
        };
    }

    private uint RemainingWeeklyAttempts(PDungeonsTypeTable type, uint used)
    {
        var limit = type.LimitParam + ExtraWeeklyAttempts(type.Id);
        return used >= limit ? 0 : limit - used;
    }

    /// <summary>
    /// Attempts used in the current day and week. The client shows LimitParam - count_day (and count_week) as the chances
    /// left, so CSDungeonsTypeInstanceData carries these, not the remaining attempts.
    /// </summary>
    public (uint UsedDay, uint UsedWeek) UsedAttempts(uint typeId, DateTimeOffset now)
    {
        var state = StateOf(typeId, now);
        return (state.UsedDay, state.UsedWeek);
    }

    public int CheckEnter(ulong dungeonId, DateTimeOffset now)
    {
        if (assets.Dungeons.Dungeon(dungeonId) is not {} dungeon)
        {
            Log.Flag("dungeon enter refused, id {DungeonId} has no table row", dungeonId);
            return (int)EnmTextCode.EnmTextDungeonsFail;
        }

        if (_current is not null)
        {
            Log.Flag("dungeon enter refused, dungeon {DungeonId} is already in progress", _current.DungeonId);
            return (int)EnmTextCode.EnmTextDungeonsIn;
        }

        var instance = assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!;
        ExpireRewards(now);

        if (_pending.Values.Any(reward => assets.Dungeons.Dungeon(reward.DungeonId)!.DungeonGroupId == dungeon.DungeonGroupId))
            return (int)EnmTextCode.EnmTextDungeonsGroupRewardPending;

        if (!IsConditionMet(dungeon.UnlockCondition) || !IsConditionMet(instance.UnlockCondition)
                                                     || !IsConditionMet(assets.Dungeons.Group(dungeon.DungeonGroupId)!.UnlockCondition))
            return (int)EnmTextCode.EnmTextDungeonsGroupCannotUnlock;

        if (instance.Type is DungeonKind.WorldBoss or DungeonKind.WorldRepeatable or DungeonKind.WorldSpecialTime
            && GroupState(dungeon.DungeonGroupId) != EnmDungeonsGroupState.EdgsUnlock)
            return (int)EnmTextCode.EnmTextDungeonsGroupCannotUnlock;

        if (instance is { LimitType: not DungeonLimit.None } type)
        {
            var (day, week) = RemainingAttempts(dungeon.DungeonTypeId, now);

            if (type.LimitType == DungeonLimit.Day && day == 0)
                return (int)EnmTextCode.EnmTextDungeonsCountMax;

            if (type.LimitType == DungeonLimit.Week && week == 0)
                return (int)EnmTextCode.EnmTextDungeonsCountMax;
        }

        return 0;
    }

    public void Enter(ulong dungeonId, uint selectDropId, uint times)
    {
        var dungeon = assets.Dungeons.Dungeon(dungeonId)!;
        var instance = assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!;
        var cost = instance.RewardMethod == DungeonRewardMethod.Direct ? checked(instance.VitalityCost * times) : 0;
        // Finish requests have no run ID. A new run ends the previous reply's retry window.
        LastHordeSettlement = null;
        _current = new DungeonRun(dungeonId, checked((uint)dungeon.BattleId.FirstOrDefault()), ids.Next(), selectDropId, times, cost);
        _selections[dungeonId] = new(dungeonId, selectDropId, times);

        Log.State("dungeon {DungeonId} entered, battle {BattleId}, play {PlayId}, runs {Times}", dungeonId, _current.BattleId, _current.PlayId,
            times);
    }

    /// <summary>
    /// The client exchanges the last finished battle of the run (0 before the first one) and derives its
    /// progress as that battle's position plus one, so sending the running battle reads as a finished run.
    /// </summary>
    public uint CompletedBattle()
    {
        return _current?.LastCompletedBattle ?? 0;
    }

    /// <summary>The battle that follows <paramref name="completed"/> in the run, or the first one.</summary>
    private uint NextBattle(ulong dungeonId, uint completed)
    {
        var battles = assets.Dungeons.Dungeon(dungeonId)!.BattleId;
        var index = completed == 0 ? -1 : battles.IndexOf(completed);
        return checked((uint)(index + 1 < battles.Count ? battles[index + 1] : battles.LastOrDefault()));
    }

    public bool IsCurrent(ulong dungeonId) => _current is {} current && current.DungeonId == dungeonId;

    public int AdoptCurrent(ulong dungeonId, uint battleId)
    {
        if (_current is not {} current || current.DungeonId != dungeonId)
            return (int)EnmTextCode.EnmTextDungeonsNotIn;

        if (battleId != current.LastCompletedBattle && battleId != current.BattleId)
            return (int)EnmTextCode.EnmTextWrongParam;

        return 0;
    }

    public void OnBattleEnded(uint fieldId, bool victory)
    {
        if (_current is not {} run) return;

        var kind = assets.Dungeons.KindOf(run.DungeonId);

        var battle = kind is DungeonKind.CharacterTutorial or DungeonKind.CharacterTrial ?
            assets.Dungeons.Dungeon(run.DungeonId)!.BattleId.FirstOrDefault(id => assets.Dungeons.BattleMatches(id, fieldId)) :
            assets.Dungeons.BattleMatches(run.BattleId, fieldId) ?
                run.BattleId :
                0;
        if (battle == 0 || !victory && kind != DungeonKind.ZombieWave) return;

        _current = run with { LastCompletedBattle = checked((uint)battle), BattleId = NextBattle(run.DungeonId, checked((uint)battle)) };
    }

    public DungeonsCurrentData? ToCurrentData() => _current is not {} run ?
        null :
        new() {
            DungeonsId = checked((uint)run.DungeonId), BattleId = run.LastCompletedBattle,
            PlayId = run.PlayId, ContinuousTimes = run.ContinuousTimes
        };

    public void AbandonCurrent()
    {
        if (_current is {} current)
            Log.Stage("dungeon {DungeonId} abandoned with battle {BattleId}", current.DungeonId, current.BattleId);
        _current = null;
    }

    public DungeonSettlement Finish(
        ulong dungeonId,
        bool victory,
        bool leave,
        uint hordeKills,
        Random random,
        DateTimeOffset now
    )
    {
        if (assets.Dungeons.Dungeon(dungeonId) is not {} dungeon)
            return DungeonSettlement.Rejected((int)EnmTextCode.EnmTextDungeonsFail);

        if (_current is not {} current || current.DungeonId != dungeonId)
        {
            Log.Stage("dungeon {DungeonId} settlement refused, current dungeon {CurrentDungeonId}", dungeonId, _current?.DungeonId);
            return DungeonSettlement.Rejected((int)EnmTextCode.EnmTextDungeonsNotIn);
        }

        var settled = !leave;
        var tutorial = assets.Dungeons.KindOf(dungeonId) == DungeonKind.CharacterTutorial;

        if (tutorial && current.TrainingSettled)
        {
            // The client can resend settlement on reconnect while this run is still open for practice.
            if (leave || !victory)
            {
                _lastRun = current;
                _lastVictory = false;
                _current = null;
            }
            return new DungeonSettlement(0, Settled: false, Victory: false, [], null);
        }

        if (settled && victory && !CanConsumeAttempt(dungeon, current.ContinuousTimes, now))
        {
            Log.Flag("dungeon {DungeonId} settlement refused, no attempts left", dungeonId);
            return DungeonSettlement.Rejected((int)EnmTextCode.EnmTextDungeonsCountMax);
        }

        // The client settles a tutorial after its training battle (s_CSM_D_CharacterTrialGameplay.DealSettlement) and then
        // goes on to an optional practice battle in the same run.
        if (settled && victory && dungeon.BattleId.Count > 0
            && (tutorial ? current.LastCompletedBattle == 0 : current.LastCompletedBattle != dungeon.BattleId[^1]))
        {
            Log.Flag("dungeon {DungeonId} settlement refused, last battle won {BattleId}", dungeonId, current.LastCompletedBattle);
            return DungeonSettlement.Rejected((int)EnmTextCode.EnmTextDungeonsFail);
        }

        _lastRun = current;
        _lastVictory = settled && victory;
        _current = tutorial && _lastVictory ? current with { TrainingSettled = true } : null;
        var rewards = new List<ItemGrant>();

        if (settled)
        {
            if (victory)
            {
                var finished = _finishes.GetValueOrDefault(dungeonId);
                _finishes[dungeonId] = checked(finished + current.ContinuousTimes);

                if (finished == 0)
                    rewards.AddRange(assets.DungeonRewards.Roll(dungeon.FirstPassRewardDrop, random));
                var instance = assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!;

                if (instance.RewardMethod == DungeonRewardMethod.Interact && current.SelectDropId != 0)
                    _pending[dungeonId] = new(dungeonId, current.SelectDropId, current.ContinuousTimes,
                        now.AddSeconds(assets.Policy.Dungeons.PendingRewardLifetimeSeconds));
                else
                {
                    ConsumeAttempt(dungeon.DungeonTypeId, current.ContinuousTimes, now);

                    for (uint index = 0; index < current.ContinuousTimes; index++)
                        rewards.AddRange(assets.DungeonRewards.Roll(current.SelectDropId, random));
                }
            }
        }

        HordeState? horde = null;

        if (settled && HordeOf(dungeonId) is {} hordeRow)
        {
            var state = _hordes.GetValueOrDefault((uint)dungeonId) ?? new HordeState((uint)dungeonId, KillCount: 0, StarAward: 0);
            var stars = StarsFor(hordeRow, hordeKills);

            for (var star = state.StarAward + 1; star <= stars; star++)
            {
                var index = (int)star - 1;

                if (index < hordeRow.FirstDrop.Count)
                    rewards.AddRange(assets.DungeonRewards.Roll(hordeRow.FirstDrop[index], random));
            }

            if (stars > 0 && stars <= state.StarAward)
            {
                var index = (int)stars - 1;

                if (index < hordeRow.CommonDrop.Count)
                    rewards.AddRange(assets.DungeonRewards.Roll(hordeRow.CommonDrop[index], random));
            }

            state = state with { KillCount = Math.Max(state.KillCount, hordeKills), StarAward = Math.Max(state.StarAward, stars) };
            _hordes[(uint)dungeonId] = state;
            horde = state;
        }

        Log.State("dungeon {DungeonId} finished, victory {Victory}, leave {Leave}, horde kills {Kills}, reward lines {RewardCount}",
            dungeonId, victory, leave, hordeKills, rewards.Count);
        return new DungeonSettlement(0, settled, settled && victory, rewards, horde, current.ContinuousTimes, current.StaminaPaid);
    }

    /// <summary>
    /// Horde row of a ZombieWave dungeon. P_HordeTable also has a row for Abyss stage 203001; the client keys horde data
    /// by ZombieWave dungeons only and fails to load the world when it receives one for another dungeon.
    /// </summary>
    private PHordeTable? HordeOf(ulong dungeonId) =>
        assets.Dungeons.Horde(dungeonId);

    public CSDungeonsData ToFullData(DateTimeOffset now)
    {
        ExpireRewards(now);

        _reportedGroups.UnionWith(assets.Dungeons.Groups.Where(group => GroupState(group.Id) != EnmDungeonsGroupState.EdgsDefault)
            .Select(group => group.Id));
        _groupsQueried = true;

        var data = new CSDungeonsData {
            CommonData = new CSDungeonsCommonData(),
            HordeData = new CSHordeData(),
            WaitRewardData = new CSDungeonsWaitReward {
                List = {
                    _pending.Values.Select(reward => new CSOneDungeonsWaitReward {
                        DungeonsId = reward.DungeonId, SelectDropId = reward.SelectDropId,
                        ContinuousTimes = reward.ContinuousTimes, ExpireTs = checked((ulong)reward.ExpiresAt.ToUnixTimeSeconds())
                    })
                }
            },
            GroupStateData = ToGroups(),
            SelectRewardData = new CSDungeonsSelectReward {
                List = {
                    _selections.Values.Select(choice => new CSOneDungeonsSelectReward {
                        DungeonsId = choice.DungeonId, SelectDropId = choice.SelectDropId, ContinuousTimes = choice.ContinuousTimes
                    })
                }
            }
        };

        foreach (var type in assets.Dungeons.TypeInstances)
        {
            var (day, week) = UsedAttempts(type.Id, now);

            data.CommonData.TypeInstanceData.Add(new CSDungeonsTypeInstanceData {
                TypeInstance = type.Id,
                CountDay = day,
                CountWeek = week
            });
        }

        foreach (var (dungeonId, count) in _finishes)
        {
            data.CommonData.DungeonsList.Add(new CSOneDungeonsFinishData {
                Id = dungeonId,
                Count = count
            });
        }

        foreach (var horde in _hordes.Values)
        {
            data.HordeData.HordeList.Add(new CSOneHordeData {
                Id = horde.HordeId,
                KillCount = horde.KillCount,
                StarAward = horde.StarAward
            });
        }

        return data;
    }

    public SCDungeonsDataNtf ToDataNotification(DateTimeOffset now)
    {
        var ntf = new SCDungeonsDataNtf();

        foreach (var type in assets.Dungeons.TypeInstances)
        {
            var (day, week) = UsedAttempts(type.Id, now);

            ntf.Info.Add(new CSDungeonsTypeInstanceData {
                TypeInstance = type.Id,
                CountDay = day,
                CountWeek = week
            });
        }

        foreach (var (dungeonId, count) in _finishes)
        {
            ntf.FinishCount.Add(new CSOneDungeonsFinishData {
                Id = dungeonId,
                Count = count
            });
        }

        return ntf;
    }

    private static uint StarsFor(PHordeTable horde, uint kills)
    {
        uint stars = 0;

        foreach (var threshold in horde.KillConditon)
        {
            if (kills >= threshold)
                stars++;
        }
        return stars;
    }

    private bool CanConsumeAttempt(PRepeatableDungeonsTable dungeon, uint count, DateTimeOffset now)
    {
        if (assets.Dungeons.TypeInstance(dungeon.DungeonTypeId) is not { LimitType: not DungeonLimit.None } type)
            return true;

        var (day, week) = RemainingAttempts(dungeon.DungeonTypeId, now);

        return type.LimitType switch {
            DungeonLimit.Day => day >= count,
            DungeonLimit.Week => week >= count,
            _ => true
        };
    }

    private void ConsumeAttempt(uint typeId, uint count, DateTimeOffset now)
    {
        var state = StateOf(typeId, now);
        _types[typeId] = state with { UsedDay = checked(state.UsedDay + count), UsedWeek = checked(state.UsedWeek + count) };
    }

    private DungeonTypeState StateOf(uint typeId, DateTimeOffset now)
    {
        if (_types.TryGetValue(typeId, out var state))
        {
            RollOver(state, now);
            return _types[typeId];
        }

        state = new DungeonTypeState(typeId, UsedDay: 0, UsedWeek: 0, now);
        _types[typeId] = state;
        return state;
    }

    private void RollOver(DungeonTypeState state, DateTimeOffset now)
    {
        var newDay = GameDay.Start(now) > GameDay.Start(state.Anchor);
        var newWeek = WeekOf(now) > WeekOf(state.Anchor);

        if (!newDay && !newWeek)
            return;

        _types[state.TypeId] = state with {
            UsedDay = newDay ? 0 : state.UsedDay,
            UsedWeek = newWeek ? 0 : state.UsedWeek,
            Anchor = now
        };
    }

    private static int WeekOf(DateTimeOffset moment)
    {
        var date = GameDay.Start(moment).UtcDateTime;
        return ISOWeek.GetYear(date) * 100 + ISOWeek.GetWeekOfYear(date);
    }
}
