using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private uint? EvaluateCollectionTarget(PTaskActionsTyped action)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var item)) return null;
        if (action.ServerParam2.Length == 0)
            return item != 0 && OwnedItemCount(item) > 0 ? 1u : null;
        if (!TargetParameter.TryId(action.ServerParam2, out var selector) || selector == 0) return null;
        if (item == 0)
            return Collections.CollectedInstances.Contains(selector) ? 1u : null;
        if (selector > uint.MaxValue || !assets.Collections.Exists((uint)selector)) return null;
        return Collections.Gathered.Contains((uint)selector) ? 1u : null;
    }
}
