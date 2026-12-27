using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Dungeons;

public sealed partial class DungeonManager
{
    private readonly TrackedSortedDictionary<ulong, DungeonRewardSelection> __tracked_selections = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, DungeonRewardSelection> _selections { get; }
    private readonly TrackedSet<uint> __tracked_unlockedGroups = [];
    [Tracked]
    private partial TrackedSet<uint> _unlockedGroups { get; }
    [Untracked]
    private DungeonRun? _lastRun;
    [Untracked]
    private bool _lastVictory;
    [Untracked]
    private bool _groupsQueried;
    [Untracked]
    private readonly HashSet<uint> _reportedGroups = [];

    public IReadOnlyDictionary<ulong, DungeonRewardSelection> Selections => _selections;
    public IReadOnlyCollection<uint> UnlockedGroups => _unlockedGroups;

    public IReadOnlyList<uint> GroupActivations()
    {
        if (!_groupsQueried) return [];

        return assets.Dungeons.Groups.Where(group => GroupState(group.Id) != EnmDungeonsGroupState.EdgsDefault
                                                     && _reportedGroups.Add(group.Id)).Select(group => group.Id).ToArray();
    }

    public DungeonRewardSelection Selection(ulong id) => _selections.GetValueOrDefault(id)
                                                         ?? new(id, assets.Dungeons.Dungeon(id)?.RewardDrop.FirstOrDefault() ?? 0, 1);

    public uint MaxContinuousTimes(ulong id, DateTimeOffset now)
    {
        var instance = assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!;
        if (instance.Type == DungeonKind.Week) return 1;

        var (day, week) = RemainingAttempts(instance.Id, now);

        return instance.LimitType switch {
            DungeonLimit.Day => day,
            DungeonLimit.Week => week,
            _ => Math.Max(1, instance.MaxContinuousTimes)
        };
    }

    public int CheckSelection(ulong id, uint drop, uint times, DateTimeOffset now, bool checkAttempts = true)
    {
        if (assets.Dungeons.Dungeon(id) is not {} dungeon) return (int)EnmTextCode.EnmTextDungeonsFail;

        if (dungeon.RewardDrop.Count == 0 ? drop != 0 : !dungeon.RewardDrop.Contains(drop))
            return (int)EnmTextCode.EnmTextDungeonsSelectRewardInvalid;

        var maxTimes = checkAttempts ? MaxContinuousTimes(id, now) : SavedSelectionLimit(dungeon.DungeonTypeId);

        if (times == 0 || times > maxTimes)
            return (int)EnmTextCode.EnmTextDungeonsCountMax;

        return 0;
    }

    private uint SavedSelectionLimit(uint typeId)
    {
        var instance = assets.Dungeons.TypeInstance(typeId)!;
        if (instance.Type == DungeonKind.Week) return 1;

        return instance.LimitType switch {
            DungeonLimit.None => Math.Max(1, instance.MaxContinuousTimes),
            // Saved runs and selections can outlast the active butler assignment.
            DungeonLimit.Week => instance.LimitParam + assets.Butlers.MaxWeeklyDungeonBonus(instance.Id),
            _ => instance.LimitParam
        };
    }

    public int SelectReward(ulong id, uint drop, uint times, DateTimeOffset now)
    {
        var result = CheckSelection(id, drop, times, now);
        if (result != 0) return result;
        if (_current?.DungeonId == id) return (int)EnmTextCode.EnmTextDungeonsIn;

        _selections[id] = new(id, drop, times);
        return 0;
    }

    private DungeonsGroupState ToGroups() => new() {
        List = {
            assets.Dungeons.Groups.Select(group => new OneDungeonsGroupState {
                DungeonsGroupId = group.Id, State = (int)GroupState(group.Id)
            })
        }
    };

    public EnmDungeonsGroupState GroupState(uint id)
    {
        var group = assets.Dungeons.Group(id)!;
        if (_unlockedGroups.Contains(id)) return EnmDungeonsGroupState.EdgsUnlock;
        if (!IsConditionMet(group.UnlockCondition)) return EnmDungeonsGroupState.EdgsDefault;

        return group.BAutoUnlock ? EnmDungeonsGroupState.EdgsUnlock : EnmDungeonsGroupState.EdgsActivate;
    }

    public int UnlockGroup(uint id)
    {
        if (assets.Dungeons.Group(id) is null) return (int)EnmTextCode.EnmTextDungeonsGroupInvalid;
        if (GroupState(id) == EnmDungeonsGroupState.EdgsDefault) return (int)EnmTextCode.EnmTextDungeonsGroupCannotUnlock;
        if (!_unlockedGroups.Add(id)) return (int)EnmTextCode.EnmTextDungeonsGroupAlreadyUnlock;

        return 0;
    }

    public int CheckReplay(ulong id)
    {
        if (_current is {} current) return current.DungeonId == id ? 0 : (int)EnmTextCode.EnmTextDungeonsIn;
        if (_lastRun?.DungeonId != id) return (int)EnmTextCode.EnmTextDungeonsNotIn;

        var instance = assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!;
        return _lastVictory && !instance.BRepeatSupport ? (int)EnmTextCode.EnmTextDungeonsFail : 0;
    }

    public void RestartCurrent()
    {
        var run = _current!;

        _current = run with {
            BattleId = checked((uint)assets.Dungeons.Dungeon(run.DungeonId)!.BattleId.FirstOrDefault()),
            LastCompletedBattle = 0, PlayId = ids.Next(), TrainingSettled = false
        };
    }
}
