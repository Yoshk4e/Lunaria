using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum AffinityMilestoneMode
{
    Once,
    Repeat
}

public sealed record AffinityGiftPolicy
{
    public AffinityMilestoneMode ReturnGifts { get; init; } = AffinityMilestoneMode.Repeat;
    public AffinityMilestoneMode ExtraGifts { get; init; } = AffinityMilestoneMode.Repeat;
}

public sealed partial class AffinityAssets
{
    private readonly Dictionary<(uint Character, uint Level), PAffinityLevel> _levels;
    private readonly Dictionary<uint, AffinityProgression> _progressions;
    private readonly Dictionary<uint, PAffinityGift> _gifts;
    private readonly Dictionary<AffinityConstant, uint> _constants;
    private readonly Dictionary<(uint Character, uint Level), IReadOnlyList<ItemGrant>> _rewards;
    private readonly Dictionary<uint, uint> _revealConditions = [];
    private readonly AffinityGiftPolicy _policy;
    private readonly HashSet<uint> _assistantPositions;

    internal AffinityAssets(GameData data)
    {
        _policy = data.Policy.AffinityGifts;
        _assistantPositions = data.PAffinityAssistantPos.Values.Where(row => !row.Temporary).Select(row => row.Id).ToHashSet();

        if (_assistantPositions.Count == 0 || _assistantPositions.Contains(0))
            throw new ResourceException("P_AffinityAssistantPos.json", "invalid permanent assistant positions");

        _levels = data.PAffinityLevel.Values.ToDictionary(row => (row.CharacterId, row.Level));
        LoadEvents(data);
        _gifts = data.PAffinityGift.Values.ToDictionary(row => row.Id);
        _constants = data.PAffinityCommon.Values.ToDictionary(row => row.Key, row => row.Value);

        _rewards = _levels.ToDictionary(pair => pair.Key,
            pair => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(pair.Value.Id, pair.Value.Reward));
        LoadSocial(data);
        var masks = data.PTextMaskTable.Values.ToDictionary(row => row.Id);

        foreach (var row in data.CAffinityCharacterBaseInfo.Values)
        {
            if (row.RevealId < 0 || row.RevealId != MathF.Truncate(row.RevealId))
                throw new ResourceException("C_AffinityCharacterBaseInfo.json", $"invalid reveal ID for {row.Id}");

            if (row.RevealId == 0) _revealConditions[row.Id] = 0;
            else if (masks.TryGetValue(checked((uint)row.RevealId), out var mask) && mask.UnlockConditionTableKey.Count <= 1)
                _revealConditions[row.Id] = mask.UnlockConditionTableKey.SingleOrDefault();
            else throw new ResourceException("P_TextMaskTable.json", $"invalid affinity reveal for {row.Id}");
        }

        foreach (var character in _levels.Values.GroupBy(row => row.CharacterId))
            if (!_revealConditions.ContainsKey(character.Key) ||
                character.OrderBy(row => row.Level).Where((row, index) => row.Level != index + 1).Any())
                throw new ResourceException("P_AffinityLevel.json", $"invalid affinity ladder for {character.Key}");

        _progressions = _levels.Values.GroupBy(row => row.CharacterId)
            .ToDictionary(group => group.Key, group => new AffinityProgression(group));

        if (!Enum.IsDefined(_policy.ReturnGifts) || !Enum.IsDefined(_policy.ExtraGifts)
                                                 || Setting(AffinityConstant.ReturnGiftAffinityThreshold) == 0 ||
                                                 Setting(AffinityConstant.EfficiencyUpAffinityThreshold) == 0
                                                 || _rewards.Values.SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId))
                                                 || _gifts.Values.Any(row => !data.Items.Exists(row.Id) || row.BasicValue == 0)
                                                 || !data.DropTable.Exists(Setting(AffinityConstant.ReturnGiftDropId)))
            throw new ResourceException("P_AffinityGift.json", "invalid affinity gift or reward definitions");
    }

    public uint Setting(AffinityConstant key) => _constants[key];
    public bool IsAssistantPosition(uint position) => _assistantPositions.Contains(position);
    public int GiftTypeCount => _gifts.Count;
    public PAffinityLevel? Level(uint character, uint level) => _levels.GetValueOrDefault((character, level));
    public PAffinityGift? Gift(uint item) => _gifts.GetValueOrDefault(item);

    public ulong Milestones(ulong total, AffinityConstant threshold)
    {
        var count = total / Setting(threshold);
        var mode = threshold == AffinityConstant.ReturnGiftAffinityThreshold ? _policy.ReturnGifts : _policy.ExtraGifts;
        return mode == AffinityMilestoneMode.Once ? Math.Min(1UL, count) : count;
    }

    public bool Unlocked(uint character, Func<uint, bool> condition) => _revealConditions.TryGetValue(character, out var id) && condition(id);

    public ulong TotalExp(uint character, uint level, uint exp) =>
        checked((_progressions.GetValueOrDefault(character)?.TotalExp(level) ?? 0UL) + exp);

    public IReadOnlyList<ItemGrant> Rewards(uint character, uint after, uint through) =>
        (_progressions.GetValueOrDefault(character)?.Levels ?? [])
        .Where(row => row.Level > after && row.Level <= through)
        .SelectMany(row => _rewards[(character, row.Level)]).ToArray();
}
