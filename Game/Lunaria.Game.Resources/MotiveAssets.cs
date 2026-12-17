using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class MotiveAssets
{
    private readonly Dictionary<uint, PMotiveTable> _motives;
    private readonly Dictionary<uint, BreakStep[]> _breaks;
    private readonly Dictionary<(uint Rare, uint Level), PMotiveLevelCostTable> _costs;
    private readonly Dictionary<(uint Level, uint Break), PMotiveLevelTemplateTable> _levels;
    private readonly Dictionary<(uint Template, uint Refine), uint> _refinements;
    private readonly Dictionary<uint, uint> _refineCaps;
    private readonly InsideAttributeAssets _inside;

    public MotiveAssets(GameData data)
    {
        _inside = data.Inside;
        _motives = data.PMotiveTable.Values.ToDictionary(row => row.Id);
        _levels = data.PMotiveLevelTemplateTable.Values.ToDictionary(row => (row.Level, row.BreakLevel));
        _costs = data.PMotiveLevelCostTable.Values.ToDictionary(row => (row.Rare, row.Level));
        _refinements = data.PMotiveRefineTemplateTable.Values
            .ToDictionary(row => (row.TemplateId, row.RefineLevel), row => row.SubAttributeScale);
        _refineCaps = data.PMotiveRefineTemplateTable.Values.GroupBy(row => row.TemplateId)
            .ToDictionary(group => group.Key, group => group.Max(row => row.RefineLevel));
        var caps = _levels.Values.GroupBy(row => row.BreakLevel)
            .ToDictionary(group => group.Key, group => group.Max(row => row.Level));
        var limits = data.PMotiveBreakLimitTable.Values.ToDictionary(row => row.BreakLevel);
        _breaks = data.PMotiveBreakTemplateTable.Values.GroupBy(row => row.TemplateId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.BreakLevel)
                .Select(row => new BreakStep(row.BreakLevel, caps[row.BreakLevel], limits[row.BreakLevel].NeedWorldLevel,
                    Pair(row.CostItemId, row.CostItemCount), row.CostCurrency)).ToArray());
        InitializeRules(data);
        foreach (var motive in _motives.Values)
        {
            if (!_breaks.ContainsKey(motive.BreakTemplateId) || !_refineCaps.ContainsKey(motive.RefineTemplateId)
                || motive.SubAttributeType.Count != motive.SubAttributeValue.Count)
                throw new ResourceException("P_MotiveTable.json", $"Motive {motive.Id} has invalid growth references");
        }
    }

    public int Count => _motives.Count;
    public bool Exists(uint id) => _motives.ContainsKey(id);
    public uint Rarity(uint id) => Row(id).Rare;
    public uint Identity(uint id) => Row(id).Identity;
    public bool IsSouvenir(uint id) => Row(id).MotiveType == MotiveType.Souvenir;
    public MotiveType Type(uint id) => Row(id).MotiveType;
    public uint MaxRefine(uint id) => _refineCaps[Row(id).RefineTemplateId];
    public uint MaxLevel(uint id) => Ladder(id)[^1].MaxLevel;
    public uint MaxBreak(uint id) => Ladder(id)[^1].BreakLevel;
    public uint BreakLevelFor(uint level) => _levels.Values.Where(row => level <= row.Level).Min(row => row.BreakLevel);
    public uint LevelCap(uint id, uint stage) => Ladder(id).Single(row => row.BreakLevel == stage).MaxLevel;
    public BreakStep? NextBreak(uint id, uint stage) => BreakStep.Next(Ladder(id), stage);
    public bool IsFullyBroken(uint id, uint stage) => stage >= MaxBreak(id);
    public uint? ExpToAdvance(uint id, uint level) => Cost(id, level).MaxExp is > 0 and var exp ? exp : null;
    public uint LevelMoney(uint id, uint level) => Cost(id, level).Money;

    private PMotiveLevelCostTable Cost(uint id, uint level) => _costs.GetValueOrDefault((Rarity(id), level))
        ?? throw new ResourceException("P_MotiveLevelCostTable.json", $"missing cost for Motive {id}, level {level}");
    private PMotiveTable Row(uint id) => _motives.GetValueOrDefault(id)
        ?? throw new ResourceException("P_MotiveTable.json", $"unknown Motive {id}");
    private BreakStep[] Ladder(uint id) => _breaks[Row(id).BreakTemplateId];

    private static IReadOnlyList<ItemGrant> Pair(List<uint> ids, List<uint> counts)
    {
        if (ids.Count != counts.Count)
            throw new ResourceException("P_MotiveBreakTemplateTable.json", "cost item/count lengths differ");
        return ids.Select((id, index) => new ItemGrant(id, counts[index])).ToArray();
    }
}
