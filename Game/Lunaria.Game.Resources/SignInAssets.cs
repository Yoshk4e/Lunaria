using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class SignInAssets
{
    private readonly Dictionary<uint, uint[]> _days;
    private readonly Dictionary<(uint Activity, uint Day), IReadOnlyList<ItemGrant>> _rewards;

    public SignInAssets(ActivityAssets activities, IReadOnlyDictionary<string, PSignInActivityRewardTable> rewards, ItemAssets items)
    {
        _days = rewards.Values.GroupBy(row => row.ActivityId).ToDictionary(group => group.Key, group => group.Select(row => row.Day).Order().ToArray());
        _rewards = rewards.Values.ToDictionary(row => (row.ActivityId, row.Day), row => RewardStrings.Parse(row.Id, row.Items));
        ActivityIds = _days.Keys.Order().ToArray();
        foreach (var (id, days) in _days)
        {
            if (activities.Get(id)?.Type != ActivityType.SignIn || days.Length == 0 || days[0] != 1 || days.Distinct().Count() != days.Length)
                throw new ResourceException("P_SignInActivityRewardTable.json", $"invalid calendar {id}");
            if (!days.SequenceEqual(Enumerable.Range(1, days.Length).Select(day => (uint)day)))
                throw new ResourceException("P_SignInActivityRewardTable.json", $"calendar {id} has missing reward days");
        }
        foreach (var grant in _rewards.Values.SelectMany(grants => grants))
            if (!items.Exists(grant.ItemId))
                throw new ResourceException("P_SignInActivityRewardTable.json", $"unknown reward item {grant.ItemId}");
    }

    public IReadOnlyList<uint> ActivityIds { get; }
    public bool Contains(uint id) => _days.ContainsKey(id);
    public IReadOnlyList<uint> Days(uint id) => _days.GetValueOrDefault(id) ?? [];
    public IReadOnlyList<ItemGrant> Items(uint id, uint day) => _rewards.GetValueOrDefault((id, day)) ?? [];
}
