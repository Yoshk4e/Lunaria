using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private uint RefreshMax(uint type) => (EWantedAwardType)type switch {
        EWantedAwardType.AddBlessSelect => (uint)Math.Max(0, Modifier(WantedAttribute.RefreshBlessCount)),
        EWantedAwardType.AddRelicSelect => (uint)Math.Max(0, Modifier(WantedAttribute.RefreshRelicCount)),
        EWantedAwardType.AddGemSelect => (uint)Math.Max(0, Modifier(WantedAttribute.RefreshGemCount)),
        _ => 0
    };

    public int RefreshAward(uint wantedId, uint awardId, ulong uid)
    {
        if (_run is not {} run || run.EntryId != wantedId || Suspended)
            return (int)EnmTextCode.EnmTextWantedNotInWanted;

        var award = run.Current.Awards.FirstOrDefault(row => row.AwardId == awardId && row.Uid == uid && !row.Chosen);
        if (award is null || award.RefreshNum >= RefreshMax(award.Type)) return (int)EnmTextCode.EnmTextWrongParam;

        var definition = assets.Wanted.Award(awardId)!;

        var options = Draw(Candidates((EWantedAwardType)award.Type, definition.Rule, run), assets.Policy.Wanted.SelectOptions, definition,
            run);
        if (options.Count != assets.Policy.Wanted.SelectOptions) return (int)EnmTextCode.EnmTextWrongParam;

        var result = SpendCoins(assets.Policy.Wanted.AwardRefreshCost);
        if (result != 0) return result;

        var refreshed = award with {
            Options = options, RefreshNum = award.RefreshNum + 1,
            Gems = award.Type == (uint)EWantedAwardType.AddGemSelect ? options.Select(id => PreviewGem(run, id)).ToArray() : []
        };
        run.Current = run.Current with { Awards = run.Current.Awards.Select(row => row.Uid == uid ? refreshed : row).ToArray() };
        FlushEffectAwards(notify: true);
        return 0;
    }
}
