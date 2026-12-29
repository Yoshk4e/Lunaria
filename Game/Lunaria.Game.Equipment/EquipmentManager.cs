using Google.Protobuf;
using Lunaria.Common;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Equipment;

public sealed partial class EquipmentManager(EquipmentAssets assets, Random random) : TrackedObject
{
    public const int Capacity = (int)EnmSizeLimit.MaxEquipmentLen;
    private const int BatchSize = 128;
    private readonly TrackedSortedDictionary<ulong, EquipmentState> __tracked_equipment = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, EquipmentState> _equipment { get; }
    [Untracked]
    private readonly HashSet<ulong> _added = [];
    [Untracked]
    private readonly HashSet<ulong> _removed = [];

    public IReadOnlyList<EquipmentState> All => _equipment.Values.ToArray();
    public EquipmentState? Get(ulong uid) => _equipment.GetValueOrDefault(uid);

    public bool Add(GuidManager guid, uint tid)
    {
        if (_equipment.Count >= Capacity || !assets.Exists(tid))
            return false;
        if (_equipment.Values.Count(entry => assets.IsMain(entry.Tid) == assets.IsMain(tid)) >= assets.Capacity(tid))
            return false;
        var uid = guid.Next();
        _equipment[uid] = new EquipmentState {
            Uid = uid, Tid = tid,
            Refinements = new uint[assets.SubAttributeCount(tid)],
            Enchants = assets.IsMain(tid) ? Enumerable.Repeat(new EquipmentEnchant(0, 0), assets.EnchantSlots).ToArray() : []
        };
        _added.Add(uid);
        return true;
    }

    public void Load(IEnumerable<EquipmentState> saved, Func<ulong, uint?> characterLevel, GuidManager guid)
    {
        _equipment.Clear();
        ClearPendingChanges();
        var occupied = new HashSet<(ulong Owner, uint Slot)>();
        foreach (var entry in saved.Where(entry => entry.Uid != 0 && assets.Exists(entry.Tid))
                     .DistinctBy(entry => entry.Uid).OrderBy(entry => entry.Uid).Take(Capacity))
        {
            if (_equipment.Values.Count(existing => assets.IsMain(existing.Tid) == assets.IsMain(entry.Tid)) >= assets.Capacity(entry.Tid))
                continue;
            var owner = characterLevel(entry.OwnerUid) is { } level && level >= assets.Level(entry.Tid)
                && occupied.Add((entry.OwnerUid, assets.Slot(entry.Tid))) ? entry.OwnerUid : 0;
            var seen = new HashSet<uint>();
            var enchants = assets.IsMain(entry.Tid)
                ? Enumerable.Range(0, assets.EnchantSlots).Select(index => {
                    var slot = entry.Enchants.ElementAtOrDefault(index);
                    return slot is not null && assets.EnchantExists(slot.Id) && seen.Add(slot.Id)
                        ? slot with { Level = Math.Min(slot.Level, assets.EnchantMax(slot.Id)) } : new EquipmentEnchant(0, 0);
                }).ToArray() : [];
            _equipment[entry.Uid] = entry with {
                OwnerUid = owner,
                Refinements = Enumerable.Range(0, assets.SubAttributeCount(entry.Tid))
                    .Select(index => Math.Min(entry.Refinements.ElementAtOrDefault(index), assets.RefineMax(entry.Tid))).ToArray(),
                Enchants = enchants,
                Candidate = assets.IsMain(entry.Tid) && assets.EnchantExists(entry.Candidate) && !seen.Contains(entry.Candidate)
                    ? entry.Candidate : 0
            };
            guid.Adopt(entry.Uid);
        }
        AcceptLoadedState();
    }

    public SCEquipmentData Query(uint page)
    {
        var max = Math.Max(1u, (uint)((_equipment.Count + BatchSize - 1) / BatchSize));
        return new SCEquipmentData {
            Result = page == 0 || page > max ? (int)EnmTextCode.EnmTextWrongParam : 0,
            PageCur = page, PageMax = max,
            Data = { page > 0 && page <= max
                ? _equipment.Values.Skip(checked((int)(page - 1) * BatchSize)).Take(BatchSize).Select(ToData) : [] }
        };
    }

    public IEnumerable<AttributeModifier> Modifiers(ulong owner) => assets.Modifiers(Loadouts(owner));

    public IReadOnlyDictionary<uint, uint> SkillLevels(ulong owner) => assets.SkillLevels(Loadouts(owner));

    private IEnumerable<EquipmentLoadout> Loadouts(ulong owner) => _equipment.Values
        .Where(entry => entry.OwnerUid == owner).Select(entry => new EquipmentLoadout(entry.Tid, entry.Refinements, entry.Enchants));

    public static CmdEquipmentData ToData(EquipmentState entry) => new() {
        Tid = entry.Tid, Uid = entry.Uid, OwnerUid = entry.OwnerUid, IsLock = entry.Locked,
        RefineLevelArray = { entry.Refinements },
        EnchantData = new CmdEquipmentEnchantData {
            Slots = { entry.Enchants.Select(slot => new CmdEquipmentEnchantSlot { Id = slot.Id, Level = slot.Level }) },
            IdCandidate = entry.Candidate, TotalCount = entry.TotalEnchantCount
        }
    };

    public IReadOnlyList<IMessage> DrainChanges()
    {
        var result = new List<IMessage>();
        foreach (var batch in _removed.Chunk(BatchSize))
            result.Add(new SCEquipmentRemoveNtf { Uids = { batch } });
        foreach (var batch in _added.Where(_equipment.ContainsKey).Select(uid => ToData(_equipment[uid])).Chunk(BatchSize))
            result.Add(new SCEquipmentAddNtf { Data = { batch } });
        ClearPendingChanges();
        return result;
    }

    public void ClearPendingChanges()
    {
        _added.Clear();
        _removed.Clear();
    }

    public void Remove(IEnumerable<ulong> uids)
    {
        foreach (var uid in uids)
        {
            if (!_equipment.Remove(uid)) continue;
            if (!_added.Remove(uid)) _removed.Add(uid);
        }
    }
}
