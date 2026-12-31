using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Inventory;

public sealed partial class ItemBagManager(GameData assets, TimeProvider? timeProvider = null) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Inventory.Bag");

    private readonly TrackedSortedDictionary<ItemStackKey, ItemStack> __tracked_stacks = [];
    [Tracked]
    private partial TrackedSortedDictionary<ItemStackKey, ItemStack> _stacks { get; }

    private readonly TrackedSet<uint> __tracked_obtained = [];
    [Tracked]
    private partial TrackedSet<uint> _obtained { get; }

    /// <summary>Every item the bag has ever held, including the ones already used up.</summary>
    public IReadOnlyCollection<uint> Obtained => _obtained;

    public int CellCap => assets.Inventory.TotalCapacity;

    public int CellsUsed => _stacks.Count;

    public bool IsFullFor(uint itemId) => _stacks.Values.Count(stack => IsEffective(stack)
        && assets.Inventory.BagId(stack.ItemId) == assets.Inventory.BagId(itemId)) >= assets.Inventory.Capacity(itemId);

    public bool IsEmpty => _stacks.Count == 0;

    public IReadOnlyList<uint> GrantStarter()
    {
        if (_stacks.Count > 0)
            return [];

        var refused = new List<uint>();

        foreach (var grant in assets.Starter.Items)
        {
            if (!Add(grant.ItemId, grant.Count).AnyStored)
                refused.Add(grant.ItemId);
        }

        return refused;
    }

    public void Load(IEnumerable<ItemStack> persisted, IEnumerable<uint>? obtained = null)
    {
        _stacks.Clear();
        _obtained.Clear();
        _obtained.UnionWith(obtained ?? []);

        foreach (var stack in persisted)
        {
            var limit = assets.Items.HoldLimit(stack.ItemId);

            if (limit == 0 || stack.Count == 0 || IsFullFor(stack.ItemId))
                continue;

            var item = assets.Items.Get(stack.ItemId)!;
            if ((item.TimeLimitType == ItemTimeLimitType.None) != (stack.ExpireTime == 0))
            {
                Log.Flag("bag load refused item {ItemId} with invalid expiry {ExpireTime}", stack.ItemId, stack.ExpireTime);
                continue;
            }
            var held = CountOf(stack.ItemId);
            if (held >= limit) continue;
            var key = new ItemStackKey(stack.ItemId, stack.ExpireTime);
            if (_stacks.ContainsKey(key))
                throw new InvalidOperationException($"Duplicate saved inventory stack {key}");
            _stacks[key] = new ItemStack {
                ItemId = stack.ItemId,
                ExpireTime = stack.ExpireTime,
                Count = Math.Min(stack.Count, limit - held),
                IsNew = stack.IsNew
            };
        }

        _obtained.UnionWith(_stacks.Values.Select(stack => stack.ItemId));
        _changed.Clear();
        AcceptLoadedState();
    }

    public uint CountOf(uint itemId, uint expireTime = 0) => checked((uint)_stacks.Values
        .Where(stack => stack.ItemId == itemId && IsEffective(stack) && (expireTime == 0 || stack.ExpireTime == expireTime))
        .Sum(stack => (long)stack.Count));

    public bool IsNew(uint itemId) => _stacks.Values.Any(stack => stack.ItemId == itemId && IsEffective(stack) && stack.IsNew);

    public IEnumerable<ItemStack> All() => _stacks.Values;

    public void ClearNewFlags(IEnumerable<uint> itemIds)
    {
        foreach (var id in itemIds)
        {
            foreach (var stack in _stacks.Values.Where(stack => stack.ItemId == id && stack.IsNew))
            {
                stack.IsNew = false;
            }
        }
    }

    public IReadOnlyList<CmdItem> ItemsData() =>
        _stacks.Values
            .Where(IsEffective)
            .Select(ToData)
            .ToList();

    private DateTimeOffset Now => (timeProvider ?? TimeProvider.System).GetUtcNow();
    private bool IsEffective(ItemStack stack) => stack.Count > 0 && (stack.ExpireTime == 0 || stack.ExpireTime > Now.ToUnixTimeSeconds());
    private static CmdItem ToData(ItemStack stack) => new() {
        ItemId = stack.ItemId, ItemNum = stack.Count, IsNew = stack.IsNew, ExpireTime = stack.ExpireTime
    };
}
