using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record TalentUpgrade(uint BreakLevel, SkillCost Cost);

public sealed class TalentAssets
{
    private readonly Dictionary<uint, uint> _templates;
    private readonly Dictionary<(uint Template, uint Node), PTalentNodeTable> _nodes;
    private readonly Dictionary<(uint Character, uint Node, uint Level), TalentUpgrade> _upgrades = [];
    private readonly Dictionary<(uint Character, uint Node), uint> _maxLevels = [];
    private readonly Dictionary<(uint Character, uint Node), AttributeModifier> _attributes = [];
    private readonly Dictionary<uint, Dictionary<uint, uint>> _skillTypes;

    public TalentAssets(
        IReadOnlyDictionary<string, PTalentTemplateTable> templates,
        IReadOnlyDictionary<string, PTalentNodeTable> nodes,
        IReadOnlyDictionary<string, PTalentSkillContentTable> skills,
        IReadOnlyDictionary<string, PTalentAttributeContentTable> attributes,
        IReadOnlyDictionary<string, PSkillGrowthTable> growths,
        InsideAttributeAssets inside)
    {
        _templates = templates.Values.ToDictionary(row => row.CharacterId, row => row.TemplateId);
        _nodes = nodes.Values.ToDictionary(row => (row.TemplateId, row.NodeId));
        if (_templates.Count == 0 || _nodes.Count == 0)
            throw new ResourceException("P_TalentNodeTable.json", "talent templates and nodes must not be empty");
        foreach (var row in skills.Values)
            AddUpgrade(row.CharacterId, row.NodeId, row.Level, row.BreakLevel,
                Cost(row.ItemIdList, row.ItemCountList, row.MoneyCount));
        foreach (var row in attributes.Values)
        {
            AddUpgrade(row.CharacterId, row.NodeId, 1, 0, Cost(row.ItemIdList, row.ItemCountList, row.MoneyCount));
            var value = checked((int)row.AttributeValue);
            _attributes.Add((row.CharacterId, row.NodeId), inside.Modifier(row.AttributeType, value));
        }
        var types = growths.Values.ToDictionary(row => row.Id, row => row.Type);
        _skillTypes = skills.Values.GroupBy(row => row.CharacterId).ToDictionary(group => group.Key,
            group => group.GroupBy(row => row.NodeId).ToDictionary(node => node.Key, node => types.GetValueOrDefault(node.First().SkillId)));
        ValidateNodes();
    }

    /// <summary>Skill type of each skill node, by node ID.</summary>
    public IReadOnlyDictionary<uint, uint> SkillNodeTypes(uint characterId) =>
        _skillTypes.GetValueOrDefault(characterId) ?? [];

    public PTalentNodeTable? Node(uint characterId, uint nodeId) =>
        _templates.TryGetValue(characterId, out var template) ? _nodes.GetValueOrDefault((template, nodeId)) : null;

    public uint MaxLevel(uint characterId, uint nodeId) => _maxLevels.GetValueOrDefault((characterId, nodeId));

    public bool IsAttributeNode(uint characterId, uint nodeId) => _attributes.ContainsKey((characterId, nodeId));

    public TalentUpgrade? Upgrade(uint characterId, uint nodeId, uint level) =>
        _upgrades.GetValueOrDefault((characterId, nodeId, level));

    public IEnumerable<AttributeModifier> Modifiers(uint characterId, IEnumerable<uint> unlockedNodes) =>
        unlockedNodes.Where(node => _attributes.ContainsKey((characterId, node)))
            .Select(node => _attributes[(characterId, node)]);

    private void AddUpgrade(uint character, uint node, uint level, uint breakLevel, SkillCost cost)
    {
        if (Node(character, node) is null || level == 0)
            throw new ResourceException("P_TalentNodeTable.json", $"invalid talent {character}/{node} level {level}");
        _upgrades.Add((character, node, level), new TalentUpgrade(breakLevel, cost));
        _maxLevels[(character, node)] = Math.Max(_maxLevels.GetValueOrDefault((character, node)), level);
    }

    private void ValidateNodes()
    {
        foreach (var ((character, node), maxLevel) in _maxLevels)
        {
            for (uint level = 1; level <= maxLevel; level++)
                if (Upgrade(character, node, level) is null)
                    throw new ResourceException("P_TalentSkillContentTable.json", $"missing talent {character}/{node} level {level}");
            if (Node(character, node)!.ParentIdList.Any(parent => MaxLevel(character, parent) == 0))
                throw new ResourceException("P_TalentNodeTable.json", $"talent {character}/{node} has an unknown parent");
        }
    }

    private static SkillCost Cost(IReadOnlyList<uint> ids, IReadOnlyList<uint> counts, uint coins)
    {
        if (ids.Count != counts.Count)
            throw new ResourceException("P_TalentSkillContentTable.json", "talent cost item/count lengths differ");
        return new SkillCost(ids.Select((id, index) => new ItemGrant(id, counts[index]))
            .Where(item => item.ItemId != 0 && item.Count > 0).ToArray(), coins);
    }
}
