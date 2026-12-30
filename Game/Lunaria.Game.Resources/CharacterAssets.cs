using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class CharacterAssets
{
    private const int SkillGroupsPerCharacter = 5;
    public int Gender(uint id) => _characters[id].GenderType;
    private readonly Dictionary<uint, BreakStep[]> _breaks = [];
    private readonly Dictionary<uint, PCharacterTable> _characters = [];

    private readonly Dictionary<(uint Level, uint Break), PLevelUpTemplateTable> _levels;
    private readonly Dictionary<(uint Rare, uint Level), PLevelUpCostTable> _levelCosts;
    private readonly Dictionary<uint, uint> _levelCaps;
    private readonly Dictionary<uint, PBreakLimitTable> _breakLimits;
    private readonly Dictionary<uint, CharacterGrowthScale> _breakGrowth = [];

    private readonly Dictionary<uint, uint[]> _skillGroups = [];
    private readonly Dictionary<uint, PSkillGrowthTable> _skillGrowth = [];

    public CharacterAssets(
        IReadOnlyDictionary<string, PCharacterTable> characters,
        IReadOnlyDictionary<string, PCharacterSkillGroupTable> skillGroups,
        IReadOnlyDictionary<string, PSkillGrowthTable> skillGrowth,
        IReadOnlyDictionary<string, PBreakTemplateTable> breaks,
        IReadOnlyDictionary<string, PLevelUpTemplateTable> levelUps,
        IReadOnlyDictionary<string, PBreakLimitTable> breakLimits,
        IReadOnlyDictionary<string, PLevelUpCostTable> levelCosts,
        IEnumerable<PTalentSkillContentTable>? talentSkills = null
    )
    {
        foreach (var row in characters.Values)
        {
            _characters[row.Id] = row;
        }

        foreach (var row in skillGroups.Values)
        {
            _skillGroups[row.Id] = row.SkillGroup.ToArray();
        }

        foreach (var row in skillGrowth.Values)
        {
            _skillGrowth[row.Id] = row;
        }
        IndexSkillGroups(talentSkills ?? []);

        _levels = levelUps.Values.ToDictionary(row => (row.Level, row.BreakLevel));
        _levelCosts = levelCosts.Values.ToDictionary(row => (row.Rare, row.Level));
        LoadBreakGrowth();

        _levelCaps = levelUps.Values.GroupBy(row => row.BreakLevel)
            .ToDictionary(group => group.Key, group => group.Max(row => row.Level));
        _breakLimits = breakLimits.Values.ToDictionary(row => row.BreakLevel);

        foreach (var group in breaks.Values.GroupBy(r => r.TemplateId))
        {
            _breaks[group.Key] = group.OrderBy(r => r.BreakLevel).Select(ToBreakStep).ToArray();
        }

        if (_breaks.Count == 0)
            throw new ResourceException("P_BreakTemplateTable.json", "p_breaktemplatetable has no rows");

        if (_levels.Count == 0)
            throw new ResourceException("P_LevelUpTemplateTable.json", "p_leveluptemplatetable has no rows");
    }

    public bool Exists(uint characterId) => _characters.ContainsKey(characterId);

    /// <summary>The profile icons that come with a character.</summary>
    public IReadOnlyList<uint> UnlockGainItems(uint characterId) => Character(characterId).UnlockGainItems;

    public uint ElementOf(uint characterId) => (uint)(_characters.GetValueOrDefault(characterId)?.ElementType ?? 0);

    public CharacterRow? Get(uint characterId)
    {
        if (!_characters.TryGetValue(characterId, out var row) ||
            !_skillGroups.TryGetValue(characterId, out var groups))
            return null;

        if (groups is not [var a, var b, var c, var d, var e])
            return null;

        return new CharacterRow(
            row.Id,
            (uint)row.IdentityType,
            (uint)row.ElementType,
            (uint)row.RareType,
            [a, b, c, d, e]);
    }

    public IReadOnlyList<(uint Group, uint InitLevel)> StartingSkillGroups(uint characterId) =>
        Get(characterId)?.SkillGroups
            .Select(group => (group, _skillGrowth.GetValueOrDefault(group)?.InitLevel ?? 0))
            .ToList() ?? [];

    private void IndexSkillGroups(IEnumerable<PTalentSkillContentTable> talentSkills)
    {
        foreach (var character in talentSkills.GroupBy(row => row.CharacterId))
        {
            var groups = character.Select(row => row.SkillId).Distinct().Order().ToArray();
            if (!_characters.ContainsKey(character.Key) || groups.Length != SkillGroupsPerCharacter
                || groups.Any(group => !_skillGrowth.ContainsKey(group)))
                throw new ResourceException("P_TalentSkillContentTable.json", $"incomplete skill groups for character {character.Key}");

            _skillGroups[character.Key] = groups;
        }
    }

    public uint LevelCap(uint characterId, uint breakLevel)
    {
        var ladder = Ladder(characterId);

        foreach (var step in ladder)
        {
            if (step.BreakLevel == breakLevel)
                return step.MaxLevel;
        }

        return breakLevel > ladder[^1].BreakLevel ? ladder[^1].MaxLevel : ladder[0].MaxLevel;
    }

    /// <summary>EXP and coins needed to leave a level. The client prices them by character rarity.</summary>
    public PLevelUpCostTable LevelCost(uint characterId, uint level)
    {
        var cost = _levelCosts.GetValueOrDefault(((uint)Character(characterId).RareType, level));

        return cost is { MaxExp: > 0 }
            ? cost
            : throw new ResourceException("P_LevelUpCostTable.json", $"missing cost for character {characterId}, level {level}");
    }

    public long LevelUpMoney(uint characterId, uint level, uint currentExp, uint addedExp, uint cap)
    {
        var pool = (ulong)currentExp + addedExp;
        long money = 0;

        for (; level < cap && LevelCost(characterId, level) is var cost && pool >= cost.MaxExp; level++)
        {
            pool -= cost.MaxExp;
            money += cost.Money;
        }

        return money;
    }

    public uint MaxLevel(uint characterId) => Ladder(characterId).Max(step => step.MaxLevel);

    public BreakStep? NextBreak(uint characterId, uint breakLevel) => BreakStep.Next(Ladder(characterId), breakLevel);

    public bool IsFullyBroken(uint characterId, uint breakLevel) =>
        breakLevel >= Ladder(characterId)[^1].BreakLevel;

    public CharacterAttributeProfile AttributeProfile(uint characterId, uint level, uint? breakLevel = null)
    {
        if (!_characters.TryGetValue(characterId, out var character))
            throw new ResourceException("P_CharacterTable.json", $"unknown character {characterId}");

        var stage = breakLevel ?? _levelCaps.Where(pair => level <= pair.Value).Min(pair => pair.Key);

        if (!_levels.TryGetValue((level, stage), out var scale))
            throw new ResourceException("P_LevelUpTemplateTable.json", $"missing level {level}, break {stage}");

        return new(characterId, character.DevelopAttributeId, character.FixedAttributeId, scale);
    }

    public uint FixedAttributeId(uint characterId) => Character(characterId).FixedAttributeId;

    public CharacterAttributeProfile WithoutBreakGrowth(CharacterAttributeProfile profile)
    {
        var growth = _breakGrowth[profile.Level.BreakLevel];

        return profile with {
            Level = profile.Level with {
                ScaleMaxhp = checked(profile.Level.ScaleMaxhp - growth.MaxHp),
                ScaleAtk = checked(profile.Level.ScaleAtk - growth.Attack),
                ScaleDef = checked(profile.Level.ScaleDef - growth.Defence)
            }
        };
    }

    private void LoadBreakGrowth()
    {
        _breakGrowth[0] = new(0, 0, 0);

        foreach (var stage in _levels.Values.Where(row => row.BreakLevel != 0).GroupBy(row => row.BreakLevel).OrderBy(group => group.Key))
        {
            var next = stage.MinBy(row => row.Level)!;

            if (!_levels.TryGetValue((next.Level, next.BreakLevel - 1), out var previous)
                || !_breakGrowth.TryGetValue(next.BreakLevel - 1, out var growth))
                throw new ResourceException("P_LevelUpTemplateTable", $"Missing breakthrough boundary at stage {next.BreakLevel}");

            _breakGrowth[next.BreakLevel] = new(checked(growth.MaxHp + next.ScaleMaxhp - previous.ScaleMaxhp),
                checked(growth.Attack + next.ScaleAtk - previous.ScaleAtk), checked(growth.Defence + next.ScaleDef - previous.ScaleDef));
        }
    }

    private readonly record struct CharacterGrowthScale(uint MaxHp, uint Attack, uint Defence);

    private PCharacterTable Character(uint id) => _characters.GetValueOrDefault(id)
                                                  ?? throw new ResourceException("P_CharacterTable.json", $"unknown character {id}");

    private BreakStep[] Ladder(uint characterId)
    {
        var template = Character(characterId).BreakUpTemplateId;

        return _breaks.GetValueOrDefault(template)
               ?? throw new ResourceException("P_BreakTemplateTable.json", $"missing break template {template}");
    }

    private BreakStep ToBreakStep(PBreakTemplateTable row) => new(
        row.BreakLevel,
        _levelCaps[row.BreakLevel],
        _breakLimits[row.BreakLevel].NeedWorldLevel,
        Pair(row.CostItemId, row.CostItemCount),
        row.CostCurrency);

    private static IReadOnlyList<ItemGrant> Pair(List<uint> ids, List<uint> counts) =>
        ids.Take(Math.Min(ids.Count, counts.Count))
            .Select((id, index) => new ItemGrant(id, counts[index]))
            .Where(grant => grant.ItemId != 0 && grant.Count > 0)
            .ToList();
}
