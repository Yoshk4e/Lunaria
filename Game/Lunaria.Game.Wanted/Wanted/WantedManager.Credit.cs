using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    public void RefreshWeek(uint worldLevel, DateTimeOffset now)
    {
        var day = GameDay.Start(now);
        var daysSinceMonday = ((int)day.DayOfWeek + 6) % 7;
        var week = day.AddDays(-daysSinceMonday).ToUnixTimeSeconds();
        if (Progress.Week == week) return;

        Progress = Progress with {
            Week = week, WeeklyCredit = 0, Claimed = [], CreditGroup = assets.WantedProgress.CreditGroup(worldLevel).Id
        };
    }

    public SCWantedCreditData CreditData() => new() {
        Result = 0, WeeklyCredit = Progress.WeeklyCredit,
        CreditGroupId = Progress.CreditGroup, CreditClaimed = { Progress.Claimed },
        CreditMaxWeek = assets.WantedProgress.CreditGroupById(Progress.CreditGroup)!.CreditMaxWeek
    };

    public void AddWeeklyCredit(uint amount)
    {
        var cap = assets.WantedProgress.CreditGroupById(Progress.CreditGroup)!.CreditMaxWeek;
        Progress = Progress with { WeeklyCredit = (uint)Math.Min(cap, (ulong)Progress.WeeklyCredit + amount) };
    }

    public IReadOnlyList<uint> ClaimableCredit => assets.WantedProgress.Awards(Progress.CreditGroup)
        .Where(row => row.Target <= Progress.WeeklyCredit && !Progress.Claimed.Contains(row.Id)).Select(row => row.Id).ToArray();

    public (int Result, IReadOnlyList<ItemGrant> Grants) ClaimCredit(IReadOnlyList<uint> requested)
    {
        var claimable = ClaimableCredit.ToHashSet();

        if (requested.Count == 0 || requested.Distinct().Count() != requested.Count || requested.Any(id => !claimable.Contains(id)))
            return ((int)EnmTextCode.EnmTextWantedCreditClaimedFull, []);

        var grants = requested.SelectMany(assets.WantedProgress.CreditReward).ToArray();
        Progress = Progress with { Claimed = Progress.Claimed.Concat(requested).Order().ToArray() };
        return (0, grants);
    }
}
