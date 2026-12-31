using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class SystemDropAssets(IEnumerable<PDropTableSystem> rows, ItemAssets items)
{
    private readonly FrozenDictionary<uint, PDropTableSystem> _rows = rows.ToFrozenDictionary(row => row.Id);

    public IReadOnlyList<ItemGrant>? FixedRewards(uint id)
    {
        if (!_rows.TryGetValue(id, out var row) || row.SubDrops.Count != 0 || row.DropGroupId.Count != 0)
            return null;

        return RewardStrings.Parse(id, row.FixedDrop);
    }

    public IReadOnlyList<ItemGrant> RequireFixedRewards(uint id)
    {
        var fixedRewards = FixedRewards(id)
            ?? throw new ResourceException("P_DropTable_System.json", $"Drop {id} is missing or requires unresolved random groups");

        var rewards = fixedRewards.Select(item => items.Exists(item.ItemId) ?
            item :
            item with {
                ItemId = items.CurrencyItemFor(checked((int)item.ItemId))
                         ?? throw new ResourceException("P_DropTable_System.json", $"Unknown item or currency alias {item.ItemId}")
            }).ToArray();

        if (rewards.Length == 0)
            throw new ResourceException("P_DropTable_System.json", $"Drop {id} has no usable fixed rewards");

        return rewards;
    }
}
