using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class SilverCreatureManager
{
    private uint __trackedInstituteLevel;
    [Tracked]
    public partial uint InstituteLevel { get; private set; }
    private uint __trackedInstituteExp;
    [Tracked]
    public partial uint InstituteExp { get; private set; }
    private uint __trackedClaimedLevel;
    [Tracked]
    public partial uint ClaimedLevel { get; private set; }

    public SliverCreatureInstituteInfo InstituteInfo() => new() {
        Level = InstituteLevel, Exp = InstituteExp, ClaimedLevel = ClaimedLevel
    };

    private void LoadInstitute(SliverCreatureInstituteInfo? saved)
    {
        InstituteLevel = Math.Min(saved?.Level ?? 0, assets.SilverCreatures.MaxInstituteLevel);
        InstituteExp = saved?.Exp ?? 0;
        ClaimedLevel = Math.Min(saved?.ClaimedLevel ?? 0, InstituteLevel);
    }

    public bool AddInstituteExp(ulong amount)
    {
        if (amount == 0) return false;
        var before = InstituteInfo();
        var remaining = Math.Min(amount, uint.MaxValue) + InstituteExp;
        while (InstituteLevel < assets.SilverCreatures.MaxInstituteLevel)
        {
            var cost = assets.SilverCreatures.ExpForLevel(InstituteLevel + 1);
            if (remaining < cost) break;
            remaining -= cost;
            InstituteLevel++;
        }
        InstituteExp = (uint)Math.Min(remaining, uint.MaxValue);
        return !before.Equals(InstituteInfo());
    }

    public IReadOnlyList<ItemGrant> ClaimRewards()
    {
        var rewards = assets.SilverCreatures.InstituteRewards(ClaimedLevel, InstituteLevel);
        ClaimedLevel = InstituteLevel;
        return rewards;
    }
}
