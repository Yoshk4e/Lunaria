namespace Lunaria.Game.Resources;

public sealed record ShopGood(
    uint Id,
    uint Group,
    uint ItemId,
    uint ItemNum,
    uint CostId,
    uint CostNum,
    uint Priority,
    uint LimitNum,
    int LimitType,
    ulong StartTime,
    ulong EndTime
)
{
    public bool IsLimited => LimitNum > 0;

    public bool Available(DateTimeOffset now) =>
        (StartTime == 0 || now.ToUnixTimeSeconds() >= (long)StartTime)
        && (EndTime == 0 || now.ToUnixTimeSeconds() <= (long)EndTime);
}
