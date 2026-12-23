using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed partial class AffinityManager
{
    public bool ReadMemories(ulong uid, IReadOnlyList<uint> ids)
    {
        var actor = Get(uid);
        if (ids.Any(id => !actor.Visits.Memories.Any(row => row.Id == id))) return false;

        _state = Replace(_state, actor with {
            Visits = actor.Visits with {
                Memories = actor.Visits.Memories.Select(row => ids.Contains(row.Id) ? row with { IsRead = true } : row).ToArray()
            }
        });
        return true;
    }

    public bool FavoriteMemory(ulong uid, uint id, bool favorite)
    {
        var actor = Get(uid);
        if (!actor.Visits.Memories.Any(row => row.Id == id)) return false;

        _state = Replace(_state, actor with {
            Visits = actor.Visits with {
                Memories = actor.Visits.Memories.Select(row => row.Id == id ? row with { IsFavorite = favorite } : row).ToArray()
            }
        });
        return true;
    }

    private void ValidateVisits(AffinitySave state, Func<ulong, uint?> character)
    {
        var positions = state.VisitedAssistantPositions;

        if (positions.Distinct().Count() != positions.Count || positions.Any(id => !assets.IsAssistantPosition(id))
                                                            || state.DailyAssistantPositions.Distinct().Count() !=
                                                            state.DailyAssistantPositions.Count
                                                            || state.DailyAssistantPositions.Any(id => !positions.Contains(id))
                                                            || state.LastOfficeInviteDay < 0 || state.LastOfficeInviteDay > state.Day
                                                            || (state.LastOfficeInviteDay == 0) != (state.OfficeInviteStreak == 0)
                                                            || state.OfficeInviteStreak > state.BestOfficeInviteStreak
                                                            || state.Characters.Any(row => !ValidVisit(row, character(row.Uid)!.Value)))
            throw new InvalidDataException("Invalid saved affinity visits");
    }

    private bool ValidVisit(AffinityCharacterState actor, uint character)
    {
        var visit = actor.Visits;
        var memories = visit.Memories;

        return visit.MeetTimestamp >= 0 && visit.MeetTimestamp <= uint.MaxValue
                                        && (visit.MeetTimestamp == 0) == (visit.CompanionDays == 0)
                                        && visit.MeetTimestamp + (long)visit.CompanionDays * SecondsPerDay <=
                                        (long)uint.MaxValue + SecondsPerDay
                                        && visit.DailyEventExp <= assets.Setting(AffinityConstant.DailyMaxEventAffinityValue)
                                        && ValidEventCounters(visit.DailyEvents, lifetime: false)
                                        && ValidEventCounters(visit.LifetimeEvents, lifetime: true)
                                        && visit.CompletedActions.Distinct().Count() == visit.CompletedActions.Count
                                        && visit.TotalCoupleActions >= visit.CompletedActions.Count
                                        && visit.CompletedActions.All(action => assets.AnimationUnlocked(character, actor.Level, action))
                                        && visit.Photos.Distinct().Count() == visit.Photos.Count
                                        && visit.Photos.All(photo => photo != 0 &&
                                                                     (visit.CompletedActions.Any(action =>
                                                                          assets.CouplePhoto(character, action) == photo)
                                                                      || actor.Social.RewardedDates.Any(id =>
                                                                          assets.Date(id)?.TaskMemoirPhotoId == photo)))
                                        && memories.Select(row => row.Id).Distinct().Count() == memories.Count
                                        && memories.Select(row => (row.Event, row.Parameter)).Distinct().Count() == memories.Count
                                        && memories.All(row =>
                                            row.Id > 0 && row.CreatedAt >= visit.MeetTimestamp && row.CreatedAt <= uint.MaxValue
                                            && row.CompanionDays > 0 && row.CompanionDays <= visit.CompanionDays &&
                                            assets.CanRecord(character, row.Event, row.Parameter));
    }

    private bool ValidEventCounters(IReadOnlyList<AffinityEventUsage> counters, bool lifetime) =>
        counters.Select(row => row.Event).Distinct().Count() == counters.Count && counters.All(row =>
            row.Event >= AffinityEventType.PoiTaskFinished && row.Event <= AffinityEventType.DungeonId && row.Count > 0
            && (assets.Event(row.Event).LimitType == AffinityEventLimit.Lifetime) == lifetime
            && (assets.Event(row.Event).LimitValue == 0 || row.Count <= assets.Event(row.Event).LimitValue));
}
