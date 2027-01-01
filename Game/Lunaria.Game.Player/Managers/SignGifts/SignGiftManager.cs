using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record SignGiftState(uint GiftId, long PurchaseTime, uint AttendedDays, uint ClaimedThrough, long LastAttendanceDay);

public sealed record SignGiftSave
{
    public IReadOnlyList<SignGiftState> Purchased { get; init; } = [];
}

public sealed partial class SignGiftManager(SignGiftAssets assets) : TrackedObject
{
    private SignGiftSave __tracked_state = new();
    [Tracked] private partial SignGiftSave _state { get; set; }
    public SignGiftSave Save => _state;

    /// <summary>The client shows every listed gift, so a fully claimed one is left out.</summary>
    public SCSignGiftListRsp Query() => new() { Gifts = { assets.Ids.Where(id => !IsFinished(id)).Select(Info) } };

    public int CheckPurchase(uint id) => !assets.Contains(id) ? (int)EnmTextCode.EnmTextSignGiftIdInvalid
        : State(id) is not null ? (int)EnmTextCode.EnmTextSignGiftAlreadyPurchased : 0;

    /// <summary>The purchase day counts as the first attended day and is claimed immediately.</summary>
    public IReadOnlyList<ItemGrant> Buy(uint id, DateTimeOffset now)
    {
        Replace(new(id, now.ToUnixTimeSeconds(), AttendedDays: 1, ClaimedThrough: 0, GameDay.Start(now).ToUnixTimeSeconds()));
        return Claim(id);
    }

    /// <summary>Count the current game day once and return the gifts whose total changed.</summary>
    public IReadOnlyList<uint> Attend(DateTimeOffset now)
    {
        var day = GameDay.Start(now).ToUnixTimeSeconds();

        var attended = _state.Purchased.Where(row => day > row.LastAttendanceDay && row.AttendedDays < assets.LastDay(row.GiftId))
            .Select(row => row with { AttendedDays = row.AttendedDays + 1, LastAttendanceDay = day }).ToArray();

        foreach (var row in attended) Replace(row);
        return attended.Select(row => row.GiftId).ToArray();
    }

    public int CheckClaim(uint id) => !assets.Contains(id) ? (int)EnmTextCode.EnmTextSignGiftIdInvalid
        : State(id) is not {} state ? (int)EnmTextCode.EnmTextSignGiftNotPurchased
        : !Claimable(state).Any() ? (int)EnmTextCode.EnmTextSignGiftNoClaimable : 0;

    public IReadOnlyList<ItemGrant> Claim(uint id)
    {
        var state = State(id)!;
        var items = Claimable(state).SelectMany(row => row.Items).ToArray();
        Replace(state with { ClaimedThrough = state.AttendedDays });
        return items;
    }

    public SignGiftInfo Info(uint id)
    {
        var state = State(id);

        // The client treats a gift as permanent only when all three shelf timestamps are zero.
        return new SignGiftInfo {
            GiftId = id,
            Purchased = state is not null,
            PurchaseTime = (ulong)(state?.PurchaseTime ?? 0),
            TotalDays = state?.AttendedDays ?? 0,
            Rewards = {
                assets.Days(id).Select(row => new SignGiftRewardElem {
                    Day = row.Day, Items = { row.Items.Select(ToProto) }, Claimed = row.Day <= (state?.ClaimedThrough ?? 0)
                })
            }
        };
    }

    public static ItemIdCount ToProto(ItemGrant item) => new() { ItemId = item.ItemId, Count = item.Count };

    public void Load(SignGiftSave state)
    {
        if (state.Purchased.DistinctBy(row => row.GiftId).Count() != state.Purchased.Count
            || state.Purchased.Any(row => !assets.Contains(row.GiftId) || row.PurchaseTime <= 0 || row.AttendedDays == 0
                                          || row.AttendedDays > assets.LastDay(row.GiftId) || row.ClaimedThrough > row.AttendedDays))
            throw new InvalidDataException("Invalid saved sign-in gifts");

        _state = state;
        AcceptLoadedState();
    }

    private bool IsFinished(uint id) => State(id) is {} state && state.ClaimedThrough >= assets.LastDay(id);

    private SignGiftState? State(uint id) => _state.Purchased.FirstOrDefault(row => row.GiftId == id);

    private IEnumerable<SignGiftDay> Claimable(SignGiftState state) =>
        assets.Days(state.GiftId).Where(row => row.Day > state.ClaimedThrough && row.Day <= state.AttendedDays);

    private void Replace(SignGiftState next) => _state = _state with {
        Purchased = _state.Purchased.Where(row => row.GiftId != next.GiftId).Append(next).OrderBy(row => row.GiftId).ToArray()
    };
}
