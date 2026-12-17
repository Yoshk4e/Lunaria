namespace Lunaria.Game.Resources.Tables;

public enum ActivityType : uint
{
    Gacha = 1, NextDayCharacter = 2, SignIn = 3, CharacterExchange = 4, Test = 5,
    Task = 6, ChallengeStage = 7, MultiReward = 8, BlindBox = 9
}

[GameTable("P_NewActivityTable.json", Root = "P_NewActivityTable")]
public sealed record PNewActivityTable : TableRow
{
    public uint Id { get; init; }
    public ActivityType Type { get; init; }
    public uint ClientSystemType { get; init; }
    public string UmgName { get; init; } = "";
    public string StartTime { get; init; } = "";
    public uint StartTimeType { get; init; }
    public string EndTime { get; init; } = "";
    public uint EndTimeType { get; init; }
    public uint SortId { get; init; }
    public ulong Name { get; init; }
    public ulong Desc { get; init; }
    public uint InfoId { get; init; }
    public uint LockDisplay { get; init; }
    public uint ShowLock { get; init; }
    public uint LevelLock { get; init; }
    public List<uint> TaskLock { get; init; } = [];
    public uint FeatureLock { get; init; }
    public uint TaskRecommend { get; init; }
    public uint PreUnlockOrNot { get; init; }
    public uint TaskPreUnlock { get; init; }
    public List<string> RewardPreview { get; init; } = [];
    public List<string> CurrencyDisplay { get; init; } = [];
    public uint RewardGainShow { get; init; }
    public uint EndMailId { get; init; }
    public uint EndMailExpireDays { get; init; }
    public uint Invalid { get; init; }
    public uint ShowUnlimitedActivityInLimitedTab { get; init; }
}
