using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record SignGiftDay(uint Day, IReadOnlyList<ItemGrant> Items);

/// <summary>Cumulative sign-in gifts: bought once, then paid out per attended day.</summary>
public sealed class SignGiftAssets
{
    private readonly Dictionary<uint, SignGiftDay[]> _days;

    public SignGiftAssets(
        IReadOnlyDictionary<string, PCumulativeSignGiftTable> gifts,
        IReadOnlyDictionary<string, PCumulativeSignGiftRewardTable> rewards,
        ItemAssets items
    )
    {
        var enabled = gifts.Values.Where(row => row.Invalid == 0).ToArray();

        // Every 1.0 gift is permanent. A sale window would need purchase and claim deadlines.
        if (enabled.FirstOrDefault(row => row.OnShelfTime != "" || row.PurchaseEndTime != "" || row.TakeDownTime != "") is {} timed)
            throw new ResourceException("P_CumulativeSignGiftTable.json", $"gift {timed.Id} has an unsupported sale window");

        _days = enabled.ToDictionary(row => row.Id, row => rewards.Values.Where(reward => reward.GiftId == row.Id)
            .OrderBy(reward => reward.Day)
            .Select(reward => new SignGiftDay(reward.Day, RewardStrings.ParseItems(reward.Id, reward.Items, items))).ToArray());

        foreach (var (id, days) in _days)
            if (days.Length == 0 || days[0].Day == 0 || days.DistinctBy(row => row.Day).Count() != days.Length)
                throw new ResourceException("P_CumulativeSignGiftRewardTable.json", $"gift {id} has invalid reward days");
    }

    public IReadOnlyList<uint> Ids => _days.Keys.Order().ToArray();
    public bool Contains(uint id) => _days.ContainsKey(id);
    public IReadOnlyList<SignGiftDay> Days(uint id) => _days[id];
    public uint LastDay(uint id) => _days[id][^1].Day;
}
