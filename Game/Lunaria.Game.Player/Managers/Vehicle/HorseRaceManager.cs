using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HorseTrackState(ulong Id, uint PersonalBest, IReadOnlyList<EnmTrackRewardType> Claimed, bool ReplayAvailable = false);
public sealed record HorseNpcResult(uint Id, uint Time);

public sealed record HorseRaceSession(ulong Track, uint Character, long? Started = null, long? Paused = null, long PausedMilliseconds = 0)
{
    public IReadOnlyList<HorseNpcResult> Npcs { get; init; } = [];
    public uint? SubmittedTime { get; init; }
    public IReadOnlyList<ItemGrant> Awarded { get; init; } = [];
}

public sealed record HorseRaceSettlement(int Result, bool InvalidTime, bool NewCompletion, IReadOnlyList<ItemGrant> Rewards)
{
    public bool Settled { get; init; }
}

public sealed partial class HorseRaceManager(HorseRaceAssets assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<ulong, HorseTrackState> __tracked_tracks = [];
    [Tracked] private partial TrackedSortedDictionary<ulong, HorseTrackState> _tracks { get; }
    [Untracked] private HorseRaceSession? _session;
    public IReadOnlyList<HorseTrackState> State => _tracks.Values.ToArray();
    public HorseRaceSession? Session => _session;
    public ulong CompletedTracks =>
        (ulong)_tracks.Values.Count(row => row.PersonalBest != 0 && assets.Track(row.Id)!.TrackType == HorseTrackType.Normal);
    public const uint MaxReplayClaims = 2;

    // The client times the race by its own frames, which can run slightly ahead of the server clock.
    private const long ClockToleranceMilliseconds = 1000;

    public HorseTrackInfo Info(ulong id)
    {
        var state = _tracks[id];

        return new HorseTrackInfo
            { TrackId = id, TrackState = EnmTrackState.Unlocked, PersonalBest = state.PersonalBest, ClaimedReward = { state.Claimed } };
    }

    public SCResHorseTrackInfo Query() => new() { Result = 0, TrackInfo = { _tracks.Keys.Select(Info) } };

    public int Unlock(ulong id)
    {
        if (assets.Track(id) is null) return (int)EnmTextCode.EnmTextHorseTrackNotFound;

        if (!_tracks.ContainsKey(id)) _tracks[id] = new(id, 0, []);
        return 0;
    }

    public int Join(ulong id, uint character, bool owned)
    {
        if (assets.Track(id) is null) return (int)EnmTextCode.EnmTextHorseTrackNotFound;
        if (!_tracks.ContainsKey(id)) return (int)EnmTextCode.EnmTextHorseTrackNotUnlocked;
        if (!owned) return (int)EnmTextCode.EnmTextWrongParam;
        if (assets.Banned(character)) return (int)EnmTextCode.EnmTextHorseCharacterBanned;

        _session = new(id, character);
        return 0;
    }

    public int Start(ulong id, DateTimeOffset now)
    {
        if (_session is not {} session || session.Track != id) return (int)EnmTextCode.EnmTextHorseTrackNotJoined;

        // A restart from the pause menu sends only another start, so it must drop the abandoned run.
        _session = new(id, session.Character, now.ToUnixTimeMilliseconds());
        return 0;
    }

    public int Pause(ulong id, bool pause, DateTimeOffset now)
    {
        if (_session is not { Started: not null, SubmittedTime: null } session || session.Track != id)
            return (int)EnmTextCode.EnmTextHorseTrackNotJoined;

        if (pause && session.Paused is null) _session = session with { Paused = now.ToUnixTimeMilliseconds() };
        else if (!pause && session.Paused is {} at)
            _session = session with {
                Paused = null, PausedMilliseconds = checked(session.PausedMilliseconds + Math.Max(0, now.ToUnixTimeMilliseconds() - at))
            };
        return 0;
    }

    private bool ValidTime(HorseRaceSession session, uint time, DateTimeOffset now) => time >= assets.Track(session.Track)!.MinFinishTime
                                                                                       && time <= Math.Max(0,
                                                                                           now.ToUnixTimeMilliseconds() -
                                                                                           session.Started!.Value -
                                                                                           session.PausedMilliseconds +
                                                                                           ClockToleranceMilliseconds);

    public int NpcFinish(ulong id, uint npc, uint time, DateTimeOffset now)
    {
        if (_session is not { Started: not null, Paused: null } session || session.Track != id)
            return (int)EnmTextCode.EnmTextHorseTrackNotJoined;

        if (session.Npcs.FirstOrDefault(row => row.Id == npc) is {} previous)
            return previous.Time == time ? 0 : (int)EnmTextCode.EnmTextWrongParam;

        if (npc == 0 || session.Npcs.Count >= assets.NpcCount(id) || !ValidTime(session, time, now))
            return (int)EnmTextCode.EnmTextWrongParam;

        // The client reports runtime character-instance IDs, not native rider-table IDs.
        _session = session with { Npcs = session.Npcs.Append(new(npc, time)).ToArray() };
        return 0;
    }

    public HorseRaceSettlement Submit(ulong id, uint time, DateTimeOffset now)
    {
        if (_session is not { Started: not null } session || session.Track != id || session.Paused is not null && time != 0)
            return new((int)EnmTextCode.EnmTextHorseTrackNotJoined, false, false, []);

        if (session.SubmittedTime is {} submitted)
            return submitted == time ?
                new(0, false, false, session.Awarded) :
                new((int)EnmTextCode.EnmTextHorseRacingFailed, false, false, []);

        if (time != 0 && !ValidTime(session, time, now))
            return new((int)EnmTextCode.EnmTextHorseRacingFailed, true, false, []);

        var state = _tracks[id];
        var first = state.PersonalBest == 0 && time != 0;
        var claimed = state.Claimed.ToHashSet();
        var rewards = new List<ItemGrant>();

        if (time != 0 && assets.Track(id)!.TrackType == HorseTrackType.Normal)
        {
            var rank = session.Npcs.Count(npc => npc.Time <= time) + 1;

            foreach (var tier in Enum.GetValues<EnmTrackRewardType>().Where(tier => tier != EnmTrackRewardType.Invalid && (int)tier >= rank))
                if (claimed.Add(tier))
                    rewards.AddRange(assets.Rewards(id, tier));
        }

        _tracks[id] = state with {
            PersonalBest = time == 0 ? state.PersonalBest : state.PersonalBest == 0 ? time : Math.Min(time, state.PersonalBest),
            Claimed = claimed.Order().ToArray(),
            ReplayAvailable = time != 0 && assets.Track(id)!.TrackType == HorseTrackType.Normal
        };
        _session = session with { SubmittedTime = time, Awarded = rewards };
        return new(0, false, first, rewards) { Settled = true };
    }

    public int CheckReplay(ulong id, uint times)
    {
        if (assets.Track(id) is not {} track) return (int)EnmTextCode.EnmTextHorseTrackNotFound;
        if (track.TrackType != HorseTrackType.Normal) return (int)EnmTextCode.EnmTextHorseTrackNotNormal;

        return times is >= 1 and <= MaxReplayClaims && _tracks.GetValueOrDefault(id)?.ReplayAvailable == true ?
            0 :
            (int)EnmTextCode.EnmTextHorseRacingFailed;
    }

    public void ConsumeReplay(ulong id) => _tracks[id] = _tracks[id] with { ReplayAvailable = false };

    public void Load(IReadOnlyList<HorseTrackState> tracks)
    {
        if (tracks.Count > (int)EnmSizeLimit.MaxHorseTrackNum || tracks.Select(row => row.Id).Distinct().Count() != tracks.Count
                                                              || tracks.Any(row => assets.Track(row.Id) is null ||
                                                                                   row.Claimed.Distinct().Count() != row.Claimed.Count
                                                                                   || row.Claimed.Any(tier =>
                                                                                       tier == EnmTrackRewardType.Invalid ||
                                                                                       !Enum.IsDefined(tier))
                                                                                   || row.PersonalBest != 0 &&
                                                                                   row.PersonalBest < assets.Track(row.Id)!.MinFinishTime
                                                                                   || assets.Track(row.Id)!.TrackType == HorseTrackType.Task &&
                                                                                   (row.Claimed.Count != 0 || row.ReplayAvailable)
                                                                                   || row.PersonalBest == 0 && (row.Claimed.Count != 0 ||
                                                                                       row.ReplayAvailable)))
            throw new InvalidDataException("Invalid saved horse racing data");

        _tracks.Clear();
        foreach (var row in tracks) _tracks[row.Id] = row;
        _session = null;
        AcceptLoadedState();
    }
}
