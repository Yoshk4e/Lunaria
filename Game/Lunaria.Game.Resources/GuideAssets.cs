using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class GuideAssets
{
    private readonly FrozenDictionary<uint, uint> _browseRewards;
    private readonly FrozenDictionary<uint, uint> _conditions;
    private readonly FrozenSet<uint> _ids;

    public GuideAssets(IReadOnlyDictionary<string, PGraphicGuideTable> rows)
    {
        var ids = new HashSet<uint>();
        var browseRewards = new Dictionary<uint, uint>();
        var conditions = new Dictionary<uint, uint>();

        foreach (var row in rows.Values)
        {
            ids.Add(row.Id);

            if (row.DropId != 0)
                browseRewards[row.Id] = row.DropId;

            conditions[row.Id] = row.UnlockCondition;
        }

        if (ids.Count == 0)
            throw new ResourceException("P_GraphicGuideTable.json", "p_graphicguidetable has no rows");

        _ids = ids.ToFrozenSet();
        _browseRewards = browseRewards.ToFrozenDictionary();
        _conditions = conditions.ToFrozenDictionary();
    }

    public int Count => _ids.Count;

    public IReadOnlyList<uint> All => _ids.Order().ToList();

    public bool Exists(uint guideId) => _ids.Contains(guideId);

    public uint ConditionOf(uint guideId) => _conditions[guideId];

    public uint BrowseRewardOf(uint guideId) => _browseRewards.GetValueOrDefault(guideId);
}
