namespace Lunaria.Game.Player.Managers;

public sealed record SignInCalendarState(uint ActivityId, uint SignedDays, uint ClaimedThrough, long LastAttendanceDay);
public sealed record SignInSave(IReadOnlyList<SignInCalendarState> Calendars, uint AttendanceDays, long? LastAttendanceDay);
