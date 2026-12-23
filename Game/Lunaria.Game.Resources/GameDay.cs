namespace Lunaria.Game.Resources;

public static class GameDay
{
    // GameTimeClockSystem refreshes at 04:00 in the server zone; this server advertises UTC.
    public const int ResetHour = 4;
    public const int TimeZoneOffsetSeconds = 0;

    public static DateTimeOffset Start(DateTimeOffset now)
    {
        var boundary = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(ResetHour);
        return now < boundary ? boundary.AddDays(-1) : boundary;
    }
}
