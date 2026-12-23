using System.Globalization;

namespace Lunaria.Game.Resources;

/// <summary>
/// Type 2 uses Param01 for interval seconds and Param02 for the offset. Limit-group data does not confirm this.
/// Types 1, 3 and 4 mean no refresh, daily and weekly. Collection quotas use 2001 and 2002 for daily and weekly resets.
/// </summary>
public sealed record RefreshPeriod(uint Id, int Kind, uint Param01, uint Param02)
{
    public const int Never = 1;
    public const int Window = 2;
    public const int Daily = 3;
    public const int Weekly = 4;

    public static RefreshPeriod None { get; } = new(Id: 0, Never, Param01: 0, Param02: 0);

    public bool ResetsEver => Kind != Never;

    public bool HasReset(DateTimeOffset anchor, DateTimeOffset now) => Kind switch {
        Daily => GameDay.Start(now) > GameDay.Start(anchor),
        Weekly => WeekOf(now) > WeekOf(anchor),
        Window => WindowOf(now) > WindowOf(anchor),
        _ => false
    };

    private static int WeekOf(DateTimeOffset moment)
    {
        var date = GameDay.Start(moment).UtcDateTime;

        return ISOWeek.GetYear(date) * 100
               + ISOWeek.GetWeekOfYear(date);
    }

    private long WindowOf(DateTimeOffset moment)
    {
        long period = Param01 > 0 ? Param01 : 86400;
        var offset = Param02 % period;
        return (moment.ToUnixTimeSeconds() - offset) / period;
    }
}
