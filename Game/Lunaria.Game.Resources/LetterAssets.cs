using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class LetterAssets
{
    private readonly Dictionary<uint, PLetters> _letters;
    private readonly Dictionary<(uint Template, uint Option), PLetterReplyContent> _options;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _costs;

    internal LetterAssets(GameData data)
    {
        _letters = data.PLetters.Values.ToDictionary(row => row.Id);
        _options = data.PLetterReplyContent.Values.ToDictionary(row => (row.TempId, row.OptionId));
        _rewards = _letters.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id, row.Reward));

        _costs = data.PLetterReplyContent.Values.ToDictionary(row => row.Id,
            row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id, row.CommitItem));

        if (_letters.Values.Any(row => !Enum.IsDefined(row.Event) || row.TriggerIntArgs.Count == 0 || row.TriggerStrArgs.Length != 0)
            || _options.Values.Any(row => !Enum.IsDefined(row.OptionType) || !Enum.IsDefined(row.Event))
            || _rewards.Values.Concat(_costs.Values).SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("P_Letters.json", "invalid letter definitions");
    }

    public IReadOnlyCollection<PLetters> All => _letters.Values;
    public PLetters? Get(uint id) => _letters.GetValueOrDefault(id);

    public PLetterReplyContent? Option(uint letter, uint option) =>
        Get(letter) is {} row ? _options.GetValueOrDefault((row.ReplyTemp, option)) : null;

    public IReadOnlyList<ItemGrant> Rewards(uint letter) => _rewards[letter];
    public IReadOnlyList<ItemGrant> Costs(uint optionRow) => _costs[optionRow];

    public uint Character(uint letter)
    {
        var visited = new HashSet<uint>();

        while (visited.Add(letter) && Get(letter) is {} row)
        {
            if (row.Event == LetterTrigger.Affinity) return checked((uint)row.TriggerIntArgs[0]);

            if (row.Event is not (LetterTrigger.PreviousLetter or LetterTrigger.ReplyOption)) break;

            letter = checked((uint)row.TriggerIntArgs[0]);
        }
        return 0;
    }
}
