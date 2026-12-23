using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Proto.BalatroClient;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private static bool BalatroLevelMatches(IReadOnlyList<string> args, uint level)
    {
        if (args.Count == 0) return true;

        var levels = UnlockAssets.NumericArgs([args[0]]);
        return levels.Contains(0UL) || levels.Contains(level);
    }

    private static bool BalatroDetailMatches(IReadOnlyList<string> args, uint value)
    {
        if (args.Count < 2) return true;

        var values = UnlockAssets.NumericArgs([args[1]]);
        return values.Contains(0UL) || values.Contains(value);
    }

    private ulong BalatroPassedProgress(IReadOnlyList<string> args) =>
        checked((ulong)Balatro.Save.PassedLevels.Count(level => BalatroLevelMatches(args, level)));

    private void RefreshBalatroRunProgress()
    {
        if (Balatro.Run is not {} run) return;

        var snapshot = ClientSnapshot.Parser.ParseFrom(run.ClientSnapshot);

        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroSingleHandScore)
                     .Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)))
            GlobalEvents.SetAtLeast(rule.SubType, rule.Args, snapshot.MaxHandScore);

        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroOwnJokerEdition)
                     .Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)))
            GlobalEvents.SetAtLeast(rule.SubType, rule.Args, checked((ulong)run.Inventory.Count(item =>
                item.ItemType == (uint)BalatroItemType.Joker
                && BalatroDetailMatches(rule.Args, item.Edition))));
        RefreshGlobalUnlocks();
    }

    private void RecordBalatroSettlement(BalatroRunInfo run, CSBalatroEndReq request, BalatroSave state, bool won)
    {
        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroEditionCardCount)
                     .Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)))
            RecordProgress([rule],
                request.EditionCards.Where(item => BalatroDetailMatches(rule.Args, item.Edition))
                    .Aggregate(0UL, (sum, item) => sum + item.Count));
        if (!won) return;

        RecordProgress(
            assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroLevelPassIncr).Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)), 1);

        if (state.TotalRefreshes == 0)
            RecordProgress(
                assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroNoRefreshPass).Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)),
                1);

        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroHandPlayCount)
                     .Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)))
            GlobalEvents.SetAtLeast(rule.SubType, rule.Args, request.PlayedHands.Where(item => BalatroDetailMatches(rule.Args, item.Type))
                .Aggregate(0UL, (sum, item) => sum + item.Count));

        foreach (var rule in assets.Unlocks.EventsOfSubType(GlobalEventSub.BalatroTotalGold)
                     .Where(rule => BalatroLevelMatches(rule.Args, run.LevelId)))
            GlobalEvents.SetAtLeast(rule.SubType, rule.Args, state.TotalGoldGained);
    }
}
