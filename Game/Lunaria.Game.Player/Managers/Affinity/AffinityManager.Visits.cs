using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed partial class AffinityManager
{
    private const long SecondsPerDay = 24 * 60 * 60;

    public void RecordCompanionTime(ulong uid, uint seconds)
    {
        var state = Get(uid);
        var total = Math.Min(state.Visits.CompanionSeconds, ulong.MaxValue - seconds) + seconds;
        _state = Replace(_state, state with { Visits = state.Visits with { CompanionSeconds = total } });
    }

    public bool ObserveMeeting(ulong uid, uint character, DateTimeOffset now)
    {
        var state = Get(uid);
        var timestamp = now.ToUnixTimeSeconds();
        var visit = state.Visits;
        if (visit.MeetTimestamp == 0) visit = visit with { MeetTimestamp = timestamp };
        var days = checked((uint)(Math.Max(0, timestamp - visit.MeetTimestamp) / SecondsPerDay + 1));
        if (state.Visits.MeetTimestamp != 0 && days <= visit.CompanionDays) return false;

        visit = visit with { CompanionDays = Math.Max(days, visit.CompanionDays) };
        state = state with { Visits = visit };
        state = AddMemory(state, character, new(0, AffinityEventType.MeetDay, 0, visit.MeetTimestamp, 1));

        foreach (var milestone in assets.Event(AffinityEventType.CompanionMilestone).RecordArgs.Where(value => value <= visit.CompanionDays))
            state = AddMemory(state, character, new(0, AffinityEventType.CompanionMilestone, milestone,
                checked(visit.MeetTimestamp + (milestone - 1L) * SecondsPerDay), milestone));
        _state = Replace(_state, state);
        return true;
    }

    public void RecordOfficeInvite(uint position, DateTimeOffset now)
    {
        if (!assets.IsAssistantPosition(position)) throw new ArgumentOutOfRangeException(nameof(position));

        var day = Math.Max(_state.Day, GameDay.Start(now).ToUnixTimeSeconds());

        var streak = day == _state.LastOfficeInviteDay ? _state.OfficeInviteStreak
            : day - _state.LastOfficeInviteDay == SecondsPerDay ? checked(_state.OfficeInviteStreak + 1) : 1;

        _state = _state with {
            VisitedAssistantPositions = _state.VisitedAssistantPositions.Append(position).Distinct().Order().ToArray(),
            LastOfficeInviteDay = day,
            OfficeInviteStreak = streak,
            BestOfficeInviteStreak = Math.Max(streak, _state.BestOfficeInviteStreak)
        };
    }

    public bool ApplyEvent(AffinityEventRequest request, Func<uint, bool> taskFinished, uint count = 1)
    {
        var type = request.Type;

        if (type < AffinityEventType.PoiTaskFinished || type > AffinityEventType.DungeonId)
            throw new ArgumentOutOfRangeException(nameof(type));

        var rule = assets.Event(type);
        if (count == 0 || rule.IntArgs.Count > 0 && !rule.IntArgs.Contains(request.Parameter)) return false;

        var actor = Get(request.Uid);
        var counters = rule.LimitType == AffinityEventLimit.Lifetime ? actor.Visits.LifetimeEvents : actor.Visits.DailyEvents;
        var used = counters.FirstOrDefault(row => row.Event == type)?.Count ?? 0;

        if (type == AffinityEventType.SetAsAssistant)
        {
            if (!assets.IsAssistantPosition(request.Parameter) || _state.DailyAssistantPositions.Contains(request.Parameter)
                                                               || _state.DailyAssistantPositions.Count >= rule.LimitValue) return false;

            _state = _state with { DailyAssistantPositions = _state.DailyAssistantPositions.Append(request.Parameter).Order().ToArray() };
            count = 1;
        } else if (rule.LimitValue != 0)
        {
            if (used >= rule.LimitValue) return false;

            count = Math.Min(count, rule.LimitValue - used);
        }

        var exp = (uint)Math.Min((ulong)rule.AffinityValue * count,
            assets.Setting(AffinityConstant.DailyMaxEventAffinityValue) - actor.Visits.DailyEventExp);
        actor = Gain(actor, request.CharacterId, exp, taskFinished);
        var updated = counters.Where(row => row.Event != type).Append(new AffinityEventUsage(type, checked(used + count))).ToArray();

        actor = actor with {
            Visits = actor.Visits with {
                DailyEventExp = actor.Visits.DailyEventExp + exp,
                DailyEvents = rule.LimitType == AffinityEventLimit.Lifetime ? actor.Visits.DailyEvents : updated,
                LifetimeEvents = rule.LimitType == AffinityEventLimit.Lifetime ? updated : actor.Visits.LifetimeEvents
            }
        };

        actor = AddMemory(actor, request.CharacterId, new(0, type, type == AffinityEventType.SetAsAssistant ? 0 : request.Parameter,
            Math.Max(request.Now.ToUnixTimeSeconds(), actor.Visits.MeetTimestamp), actor.Visits.CompanionDays));
        _state = Replace(_state, actor);
        return true;
    }

    public uint CompleteCoupleAction(ulong uid, uint character, uint action)
    {
        var actor = Get(uid);
        var photo = assets.CouplePhoto(character, action);
        var unlocked = photo != 0 && !actor.Visits.Photos.Contains(photo);

        _state = Replace(_state, actor with {
            Visits = actor.Visits with {
                TotalCoupleActions = checked(actor.Visits.TotalCoupleActions + 1),
                CompletedActions = actor.Visits.CompletedActions.Append(action).Distinct().Order().ToArray(),
                Photos = unlocked ? actor.Visits.Photos.Append(photo).Order().ToArray() : actor.Visits.Photos
            }
        });
        return unlocked ? photo : 0;
    }

    private AffinityCharacterState AddMemory(AffinityCharacterState actor, uint character, AffinityMemory memory)
    {
        var memories = actor.Visits.Memories;

        if (!assets.CanRecord(character, memory.Event, memory.Parameter)
            || memories.Any(row => row.Event == memory.Event && row.Parameter == memory.Parameter)) return actor;

        var id = checked((memories.Count == 0 ? 0 : memories.Max(row => row.Id)) + 1);
        return actor with { Visits = actor.Visits with { Memories = memories.Append(memory with { Id = id }).ToArray() } };
    }
}
