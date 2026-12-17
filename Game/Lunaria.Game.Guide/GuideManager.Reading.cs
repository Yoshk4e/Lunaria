using Msg;
using Lunaria.Game.Logging;

namespace Lunaria.Game.Guide;

public sealed partial class GuideManager
{
    public int CheckRead(IReadOnlyList<uint> ids, Func<uint, bool> conditionMet)
    {
        if (ids.Count == 0 || ids.Count > (int)EnmSizeLimit.MaxGuideLen || ids.Any(id => !assets.Guides.Exists(id)))
            return (int)EnmTextCode.EnmTextWrongParam;
        return ids.Any(id => !IsRead(id) && !conditionMet(assets.Guides.ConditionOf(id)))
            ? (int)EnmTextCode.EnmTextGuideIdNotUnlocked : 0;
    }

    public IReadOnlyList<uint> MarkRead(IEnumerable<uint> ids)
    {
        var changed = new List<uint>();
        foreach (var id in ids.Distinct())
        {
            if (!assets.Guides.Exists(id) || IsRead(id)) continue;
            _entries[id] = new GuideEntry { Read = true };
            Log.Event("guide {GuideId} read", id);
            changed.Add(id);
        }
        return changed;
    }
}
