using Lunaria.Common.Tracking;
using Lunaria.Common;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Motives;

public sealed partial class MotiveManager(GameData assets) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Motives");

    public int Capacity => checked((int)assets.Inventory.Capacity(BagType.Motive));

    private readonly TrackedSortedDictionary<ulong, MotiveState> __tracked_motives = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, MotiveState> _motives { get; }
    public IReadOnlyList<ulong> ChangedIds => _motives.Changes.ChangedKeys.Cast<ulong>().ToArray();

    public IReadOnlyList<MotiveState> All => _motives.Values.ToList();
    public bool IsEmpty => _motives.Count == 0;
    public int Count => _motives.Count;

    public void Load(IEnumerable<MotiveState> persisted)
    {
        _motives.Clear();
        ClearPendingChanges();

        foreach (var motive in persisted
                     .Where(m => m.UniqId != 0 && assets.Motives.Exists(m.MotiveId))
                     .DistinctBy(m => m.UniqId)
                     .OrderBy(m => m.UniqId)
                     .Take(Capacity)
                     .Select(Clamp))
        {
            _motives[motive.UniqId] = motive;
        }
        AcceptLoadedState();
    }

    public MotiveGrant Add(GuidManager guid, uint motiveId, ulong claimTime)
    {
        if (!assets.Motives.Exists(motiveId))
            return MotiveGrant.Rejected((int)EnmTextCode.EnmTextMotiveConfInvalid);

        if (_motives.Count >= Capacity)
            return MotiveGrant.Rejected((int)EnmTextCode.EnmTextCountGroupLimit);

        var uniqId = guid.Next();

        _motives[uniqId] = new MotiveState {
            UniqId = uniqId,
            MotiveId = motiveId,
            ItemId = assets.Motives.ItemId(motiveId),
            ClaimTime = claimTime,
            Level = assets.Motives.MinLevel,
            Exp = 0,
            RefineLevel = assets.Motives.MinRefine,
            BreakLevel = assets.Motives.MinBreak,
            Locked = assets.Motives.Rarity(motiveId) >= assets.Motives.AutoLockRare,
            EquipedTarget = 0
        };

        MarkChanged(_motives[uniqId]);
        return new MotiveGrant(Code: 0, uniqId);
    }

    public MotiveState? Get(ulong uniqId) => _motives.GetValueOrDefault(uniqId);

    public bool Owns(ulong uniqId) => _motives.ContainsKey(uniqId);

    private MotiveState Clamp(MotiveState motive)
    {
        var stage = Math.Clamp(motive.BreakLevel, assets.Motives.MinBreak, assets.Motives.MaxBreak(motive.MotiveId));
        var cap = assets.Motives.LevelCap(motive.MotiveId, stage);
        var level = Math.Clamp(motive.Level, assets.Motives.MinLevel, cap);
        return motive with {
            Level = level,
            BreakLevel = stage,
            RefineLevel = Math.Clamp(motive.RefineLevel, assets.Motives.MinRefine, assets.Motives.MaxRefine(motive.MotiveId)),
            Exp = level >= cap ? 0 : Math.Min(motive.Exp, (assets.Motives.ExpToAdvance(motive.MotiveId, level) ?? 1) - 1),
            ItemId = assets.Motives.ItemId(motive.MotiveId)
        };
    }

    public IReadOnlyList<CmdMotiveData> ListData() =>
        _motives.Values
            .Take(Capacity)
            .Select(ToCmdMotiveData)
            .ToList();

    private const int BatchSize = 128;

    public SCMotiveQuery Query(uint page)
    {
        var pageMax = Math.Max(1u, (uint)((Count + BatchSize - 1) / BatchSize));
        if (page == 0 || page > pageMax)
            return new SCMotiveQuery { Result = (int)EnmTextCode.EnmTextWrongParam, PageCur = page, PageMax = pageMax };
        return new SCMotiveQuery {
            Result = 0, PageCur = page, PageMax = pageMax,
            MotiveElems = { _motives.Values.Skip(checked((int)(page - 1) * BatchSize)).Take(BatchSize).Select(ToCmdMotiveData) },
            UnlockedSkinIds = { UnlockedSkins }
        };
    }

    public CmdMotiveData ToCmdMotiveData(MotiveState motive) => new() {
        MotiveUniqId = motive.UniqId,
        ClaimTime = motive.ClaimTime,
        Level = motive.Level,
        Refine = motive.RefineLevel,
        LockState = motive.Locked ? 1u : 0u,
        Exp = motive.Exp,
        BreakLevel = motive.BreakLevel,
        MotiveId = motive.MotiveId,
        SkinId = SkinOf(motive.UniqId)
    };

    private void Replace(MotiveState motive)
    {
        if (!_motives.ContainsKey(motive.UniqId))
            return;

        _motives[motive.UniqId] = motive;

        MarkChanged(motive);
    }
}
