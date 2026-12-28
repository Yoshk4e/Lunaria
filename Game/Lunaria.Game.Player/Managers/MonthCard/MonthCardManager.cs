using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public enum MonthCardExpiryNotice
{
    None,
    ThreeDays,
    OneDay,
    Expired
}

public sealed record MonthCardState(
    uint CardId,
    DateTimeOffset OverdueAt,
    DateTimeOffset RewardAt,
    MonthCardExpiryNotice LastNotice = MonthCardExpiryNotice.None
);

public sealed record MonthCardPurchase(
    int Result,
    MonthCardState? State,
    IReadOnlyList<ItemGrant> Immediate,
    IReadOnlyList<ItemGrant> Daily
);

public sealed partial class MonthCardManager(GameData assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, MonthCardState> __tracked_cards = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, MonthCardState> _cards { get; }

    public IReadOnlyDictionary<uint, MonthCardState> Cards => _cards;

    public void Load(IEnumerable<(uint CardId, long OverdueUnix, long RewardUnix)> persisted) =>
        LoadStates(persisted.Select(row => new MonthCardState(row.CardId,
            DateTimeOffset.FromUnixTimeSeconds(row.OverdueUnix), DateTimeOffset.FromUnixTimeSeconds(row.RewardUnix))));

    internal void LoadStates(IEnumerable<MonthCardState> persisted)
    {
        _cards.Clear();

        foreach (var row in persisted)
        {
            if (assets.Charge.MonthCardOf(row.CardId) is null)
                continue;

            _cards[row.CardId] = row;
        }
        AcceptLoadedState();
    }

    public CSMonthCardElem CardData(uint cardId) => new() {
        CardId = cardId,
        ExpireTime = _cards.TryGetValue(cardId, out var state) ? checked((ulong)state.OverdueAt.ToUnixTimeSeconds()) : 0,
        SystemDisable = assets.Policy.DisabledMonthCards.Contains(cardId)
    };

    public IReadOnlyList<CSMonthCardElem> Query() =>
        assets.Charge.MonthCards.OrderBy(card => card.Id).Select(card => CardData(card.Id)).ToArray();

    public MonthCardPurchase Buy(uint cardId, DateTimeOffset now)
    {
        var code = CanBuy(cardId, now);

        if (code != 0)
            return new(code, null, [], []);

        var card = assets.Charge.MonthCardOf(cardId)!;
        var previous = _cards.GetValueOrDefault(cardId);
        var active = previous is not null && previous.OverdueAt > now;
        var baseTime = active ? previous!.OverdueAt : GameDay.Start(now);
        var lastReward = active ? previous!.RewardAt : GameDay.Start(now).AddDays(-1);
        _cards[cardId] = new MonthCardState(cardId, baseTime.AddDays(card.ChargeDays), lastReward);
        var daily = CollectDailyGrant(_cards[cardId], now);
        return new(0, _cards[cardId], assets.Charge.ImmediateRewards(cardId), daily);
    }

    public int CanBuy(uint cardId, DateTimeOffset now)
    {
        var card = assets.Charge.MonthCardOf(cardId);

        if (card is null)
            return (int)EnmTextCode.EnmTextMonthCardIdInvalid;

        if (assets.Policy.DisabledMonthCards.Contains(cardId))
            return (int)EnmTextCode.EnmTextSystemDisabledByAdmin;

        // The client counts remaining days after the next daily reset.
        var remaining = _cards.TryGetValue(cardId, out var state) && state.OverdueAt > now ?
            Math.Max(0, Math.Ceiling((state.OverdueAt - GameDay.Start(now).AddDays(1)).TotalDays)) :
            0;
        return remaining + card.ChargeDays > card.DaysUplimit ? (int)EnmTextCode.EnmTextMonthCardDayUplimit : 0;
    }

    public IReadOnlyList<(uint CardId, IReadOnlyList<ItemGrant> Grant)> DueDailyGrants(DateTimeOffset now)
    {
        var due = new List<(uint, IReadOnlyList<ItemGrant>)>();

        foreach (var state in _cards.Values.ToList())
        {
            var grant = CollectDailyGrant(state, now);

            if (grant.Count > 0)
                due.Add((state.CardId, grant));
        }
        return due;
    }

    internal void SendDueExpiryNotices(DateTimeOffset now, Func<uint, bool> send)
    {
        foreach (var state in _cards.Values.ToArray())
        {
            var card = assets.Charge.MonthCardOf(state.CardId)!;
            // The reminder text names the remaining day count, so missed reminder windows are skipped.
            var (notice, template) = (state.OverdueAt - now).TotalDays switch {
                <= 0 => (MonthCardExpiryNotice.Expired, card.ExpiredEmail),
                <= 1 => (MonthCardExpiryNotice.OneDay, card.RemindMail1),
                > 2 and <= 3 => (MonthCardExpiryNotice.ThreeDays, card.RemindMail3),
                _ => (MonthCardExpiryNotice.None, 0u)
            };

            if (notice > state.LastNotice && template != 0 && send(template))
                _cards[state.CardId] = state with { LastNotice = notice };
        }
    }

    private IReadOnlyList<ItemGrant> CollectDailyGrant(MonthCardState state, DateTimeOffset now)
    {
        // The native table specifies a daily login reward. Missed days do not accumulate.
        if (now >= state.OverdueAt || GameDay.Start(now) <= GameDay.Start(state.RewardAt))
            return [];

        _cards[state.CardId] = state with { RewardAt = now };
        return assets.Charge.DailyRewards(state.CardId);
    }
}
