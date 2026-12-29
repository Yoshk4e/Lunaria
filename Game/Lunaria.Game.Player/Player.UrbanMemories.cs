using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private UrbanMemoryInfo ToUrbanMemory(uint id)
    {
        var state = Memories.District(id);

        return new() {
            UrbanMemoryId = id, Level = state.Level, Experience = state.Experience,
            LevelRewards = {
                Enumerable.Range(1, checked((int)assets.Memories.MaxLevel(id))).Select(level => new UrbanMemoryRewardInfo {
                    UrbanMemoryId = id, Level = (uint)level, IsRewarded = state.ClaimedLevels.Contains((uint)level)
                })
            }
        };
    }

    public SCUrbanMemoryGetData UrbanMemoryData() => new() {
        UrbanMemoryList = { assets.Memories.Districts.OrderBy(row => row.Id).Select(row => ToUrbanMemory(row.Id)) },
        ObserveCollectionList = {
            assets.Memories.Observations.OrderBy(row => row.Id).Select(row => new ObserveCollectionInfo {
                ObserveCfgId = row.Id, ObserveState = Memories.Observed(row.Id)
            })
        }
    };

    public SCUrbanMemoryObserveResponse ObserveMemory(uint id)
    {
        using var operation = BeginOperation();
        var reply = new SCUrbanMemoryObserveResponse { ObserveCfgId = id, ObserveState = Memories.Observed(id) };

        if (assets.Memories.Observation(id) is not {} row)
        {
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryConfigNotFound;
            return reply;
        }

        if (reply.ObserveState == EnmObserveCollectibleState.EnmOcsFullyObserved)
        {
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryAlreadyObserved;
            return reply;
        }

        var unlocked = row.UrbanMemoryLevelGroupId == 0 || assets.Memories.Gate(row.UrbanMemoryLevelGroupId) is {} gate
            && Memories.District(gate.UrbanMemoryId).Level >= gate.UrbanMemoryLevel;

        if (!unlocked && row.ObserveCollectionType != ObservationKind.Tag)
        {
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryConditionNotMet;
            return reply;
        }
        reply.ObserveState = unlocked ? EnmObserveCollectibleState.EnmOcsFullyObserved : EnmObserveCollectibleState.EnmOcsMarked;
        Memories.Observe(id, reply.ObserveState);

        if (unlocked)
        {
            if (row.ObserveExp.Count == 2)
            {
                var memory = GainUrbanMemory(row.ObserveExp[0], row.ObserveExp[1], EnmLevelUpReason.EnmLurReasonObserve);
                reply.NewLevel = memory.Level;
                reply.NewExperience = memory.Experience;
            }
            var delivery = GrantRewards(assets.Memories.ObservationRewards(id), EnmItemReason.EnmItemChangeUrbanMemoryObserveReward);
            foreach (var notification in delivery.Presentation) _changes.Add(notification);
            Gameplay.Publish(new ObservationCompleted());
        }
        return reply;
    }

    public SCUrbanMemoryReadBookResponse ReadMemoryBook(uint item)
    {
        using var operation = BeginOperation();
        var reply = new SCUrbanMemoryReadBookResponse { BookItemId = item };

        if (!assets.Memories.IsBook(item)) reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryNotBookItem;
        else if (!Memories.Save.ReadBooks.Contains(item) && OwnedItemCount(item) == 0)
            reply.Result = (int)EnmTextCode.EnmTextUrbanMemoryBookNotFound;
        else
        {
            Memories.ReadBook(item);
            RecordCompendiumAcquisition([item]);
        }
        return reply;
    }

    private DistrictMemory GainUrbanMemory(uint id, ulong amount, EnmLevelUpReason reason)
    {
        var before = Memories.District(id).Level;
        var next = Memories.Gain(id, amount);

        if (next.Level > before)
            _changes.Add(new SCUrbanMemoryLevelUpNtf {
                UrbanMemoryId = id, OldLevel = before, NewLevel = next.Level,
                NewExperience = next.Experience, Reason = reason
            });
        RefreshGlobalUnlocks();
        return next;
    }
}
