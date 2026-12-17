namespace Lunaria.Game.Resources;

public enum BagType
{
    Normal = 1,
    Motive = 2,
    Task = 3,
    Gem = 4,
    Equipment = 5,
    MainEquipment = 6
}

public enum ItemTimeLimitType
{
    None = 0,
    Absolute = 1,
    Cooldown = 2,
    Cycle = 3,
    NextWeek = 4
}

public enum ItemRefreshType
{
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public enum ItemLimitOverflow
{
    Retain = 0,
    Discard = 1
}
