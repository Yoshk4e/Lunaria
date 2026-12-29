using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResUnlockHorseTrack UnlockHorseTrack(ulong id) => new() { TrackId = id, Result = HorseRaces.Unlock(id) };

    public SCResJoinHorseTrack JoinHorseTrack(ulong id, uint character)
    {
        using var operation = BeginOperation();
        var owned = Characters.All.Any(row => row.CharacterId == character) || assets.HorseRacing.IsTaskRider(id, character);

        var code = InWantedRun || Battles.Current is not null || Dungeons.Current is not null ?
            (int)EnmTextCode.EnmTextHorseRacingFailed :
            HorseRaces.Join(id, character, owned);
        return new SCResJoinHorseTrack { Result = code, TrackId = id, CharacterId = character };
    }

    public SCResHorseTrackLoadingInfo HorseTrackLoading()
    {
        var session = HorseRaces.Session;

        return session is null ?
            new() { Result = (int)EnmTextCode.EnmTextHorseTrackNotJoined } :
            new() {
                Result = 0, TrackId = session.Track, CharacterId = session.Character,
                PersonalBest = HorseRaces.Info(session.Track).PersonalBest
            };
    }

    public SCResStartHorseRace StartHorseRace(ulong id, uint character)
    {
        using var operation = BeginOperation();

        var code = InWantedRun || Battles.Current is not null || Dungeons.Current is not null ?
            (int)EnmTextCode.EnmTextHorseRacingFailed :
            HorseRaces.Start(id, character, UtcNow);
        return new SCResStartHorseRace { Result = code, TrackId = id, CharacterId = character };
    }

    public int PauseHorseRace(ulong id, bool pause)
    {
        using var operation = BeginOperation();
        return HorseRaces.Pause(id, pause, UtcNow);
    }

    public SCResReportNpcFinish HorseRaceNpcFinish(ulong id, uint npc, uint time)
    {
        using var operation = BeginOperation();
        return new SCResReportNpcFinish { Result = HorseRaces.NpcFinish(id, npc, time, UtcNow), TrackId = id, NpcId = npc };
    }

    public SCResSubmitHorseRaceResult SubmitHorseRace(ulong id, uint time)
    {
        using var operation = BeginOperation();
        var result = HorseRaces.Submit(id, time, UtcNow);

        if (result.Settled)
        {
            if (time > 0) RecordTaskEvent(ServerTarget.CompleteHorseRace, id);
            var delivery = GrantRewards(result.Rewards, EnmItemReason.EnmItemChangeHorseRacing);
            foreach (var notification in delivery.Presentation) _changes.Add(notification);
            _changes.Add(new SCHorseTrackInfoNtf { TrackInfo = HorseRaces.Info(id) });
            RefreshGlobalUnlocks();
        }

        return new SCResSubmitHorseRaceResult {
            Result = result.Result, TrackId = id, FinishTime = time, IsCheat = result.InvalidTime,
            Items = { result.Rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) }
        };
    }

    public SCHorseRaceClaimReplayRewardRsp ClaimHorseReplay(ulong id, uint times)
    {
        using var operation = BeginOperation();
        var code = HorseRaces.CheckReplay(id, times);
        var reply = new SCHorseRaceClaimReplayRewardRsp { Result = code };
        if (code != 0) return reply;

        IntelRiskData();
        var cost = (ulong)assets.HorseRacing.Track(id)!.ReplayRiskCost * times;
        reply.Result = IntelRisk.CheckSpend(cost);
        if (reply.Result != 0) return reply;

        var rewards = assets.HorseRacing.Replay(id, times);
        IntelRisk.Spend(checked((uint)cost));
        HorseRaces.ConsumeReplay(id);
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeHorseRacing);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
        _changes.Add(IntelRiskNotification());
        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCostTotal), checked((uint)cost));
        RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.RiskValueCost), checked((uint)cost));
        reply.ReplayRewards.AddRange(rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
        return reply;
    }
}
