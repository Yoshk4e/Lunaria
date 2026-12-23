using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RefreshMultiRewards()
    {
        foreach (var notification in MultiRewards.Refresh(UtcNow)) _changes.Add(notification);
    }

    public SCMultiRewardActivityDataRsp MultiRewardData(uint id)
    {
        using var operation = BeginOperation();
        RefreshMultiRewards();
        if (assets.MultiRewards.Activity(id) is null) return new() { ActivityId = id, Result = (int)EnmTextCode.EnmTextWrongParam };

        var code = Activities.AccessCode(id, ActivityContext());
        return new() { ActivityId = id, Result = code, RemainCount = code == 0 ? MultiRewards.Remaining(id) : 0 };
    }

    private IReadOnlyList<ItemGrant> DungeonActivityRewards(ulong dungeon, uint drop, uint claims)
    {
        RefreshMultiRewards();
        var context = ActivityContext();
        var type = assets.Dungeons.Dungeon(dungeon)!.DungeonTypeId;
        var rewards = new List<ItemGrant>();

        foreach (var activity in assets.MultiRewards.Activities.Where(row => row.Type == MultiRewardGameplay.Dungeon
                                                                             && (row.Param.Count == 0 || row.Param.Contains(type)) &&
                                                                             Activities.IsOpen(row.Id, context)))
        {
            var consumed = MultiRewards.Consume(activity.Id, claims, UtcNow);
            // Factor is the activity's extra rolls; the regular claim is delivered separately.
            var rolls = (ulong)consumed * activity.Factor;
            for (ulong index = 0; index < rolls; index++) rewards.AddRange(assets.DungeonRewards.Roll(drop, RandomSources.Loot));

            if (consumed > 0)
                _changes.Add(new SCMultiRewardActivityCountNtf
                    { ActivityId = activity.Id, RemainCount = MultiRewards.Remaining(activity.Id) });
        }
        return rewards;
    }
}
