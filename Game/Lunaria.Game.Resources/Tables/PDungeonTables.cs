namespace Lunaria.Game.Resources.Tables;

[GameTable("P_RepeatableDungeonsTable.json", Root = "P_RepeatableDungeonsTable")]
public record PRepeatableDungeonsTable : TableRow
{
    public ulong Id { get; init; }
    public uint DungeonTypeId { get; init; }
    public uint DungeonGroupId { get; init; }
    public uint TmpTeamId { get; init; }
    public List<ulong> BattleId { get; init; } = [];
    public ulong MapId { get; init; }
    /// <summary>Seconds before the dungeon times out.</summary>
    public uint DungeonTime { get; init; }
    public uint MonsterLevel { get; init; }
    public List<uint> RewardDrop { get; init; } = [];
    /// <summary>First-clear reward drop, or 0.</summary>
    public uint FirstPassRewardDrop { get; init; }
    public uint UnlockCondition { get; init; }
}

[GameTable("P_DungeonsTypeTable.json", Root = "P_DungeonsTypeTable")]
public record PDungeonsTypeTable : TableRow
{
    public uint Id { get; init; }
    public DungeonKind Type { get; init; }
    /// <summary>DungeonLimitType: 1 none, 2 weekly, 3 daily.</summary>
    public DungeonLimit LimitType { get; init; }
    /// <summary>Maximum completions per reset period.</summary>
    public uint LimitParam { get; init; }
    public uint VitalityCost { get; init; }
    public bool Exit { get; init; }
    /// <summary>Entry HP as a fraction of maximum HP, in basis points.</summary>
    public uint CharacterHpRatio { get; init; }
    public uint CharacterPermanentLiquidRatio { get; init; }
    public uint TemporaryLiquidRatio { get; init; }
    public uint MinPassTime { get; init; }
    public uint UnlockCondition { get; init; }
    public uint MultiReward { get; init; }
    public DungeonRewardMethod RewardMethod { get; init; }
    public uint MultiRewardCondition { get; init; }
    public bool BRepeatSupport { get; init; }
    public uint MaxContinuousTimes { get; init; }
    public DungeonTeamType DungeonTeamType { get; init; }
    public uint DungeonStartBattle { get; init; }
}

/// <summary>
/// A dungeon's BattleID lists these rows; the client fights and reports BattleFieldID, which differs
/// from the row ID for the hordes and some story dungeons (11120201 fights on 100100705).
/// </summary>
[GameTable("C_RepeatableDungeonsBattleTable.json", Root = "C_RepeatableDungeonsBattleTable")]
public record CRepeatableDungeonsBattleTable : TableRow
{
    public uint Id { get; init; }
    public ulong BattleFieldId { get; init; }
    public ulong BattleAreaId { get; init; }
    public uint LimitTime { get; init; }
}

/// <summary>Horde IDs match dungeon IDs. Each star has separate first-clear and repeat rewards.</summary>
[GameTable("P_HordeTable.json", Root = "P_HordeTable")]
public record PHordeTable : TableRow
{
    public ulong Id { get; init; }
    public List<uint> KillConditon { get; init; } = [];
    public List<uint> FirstDrop { get; init; } = [];
    public List<uint> CommonDrop { get; init; } = [];
}

[GameTable("S_DropTable.json", Root = "S_DropTable")]
public record SDropTable : TableRow
{
    public uint Id { get; init; }
    public uint DropId { get; init; }
    public uint GroupId { get; init; }
    public uint ItemId { get; init; }
    public uint ItemCount { get; init; }
    /// <summary>Chance in basis points. 10000 guarantees a drop and null marks a weighted row.</summary>
    public uint? Odds { get; init; }
    /// <summary>Pick weight within the group. Null on fixed rows.</summary>
    public uint? Weight { get; init; }
}

[GameTable("P_RepeatableDungeonsGroupTable.json", Root = "P_RepeatableDungeonsGroupTable")]
public sealed record PRepeatableDungeonsGroupTable : TableRow
{
    public uint Id { get; init; }
    public uint UnlockCondition { get; init; }
    public ulong TeleportPointId { get; init; }
    public bool BAutoUnlock { get; init; }
}

[GameTable("S_DungeonDropTable.json", Root = "S_DropTable")]
public sealed record SDungeonDropTable : SDropTable;

/// <summary>
/// One possible result of a 30 vitality reward in an Implement Overhaul dungeon. The client only lists set icons, so the
/// rows are results recorded on the official 1.0 server. Difficulties 5 and 6 have no record yet and repeat difficulty 4.
/// </summary>
[GameTable("S_ImplementDropTable.json", Root = "S_ImplementDropTable")]
public sealed record SImplementDropTable : TableRow
{
    public uint Id { get; init; }
    public uint Difficulty { get; init; }
    public uint EquipmentLevel { get; init; }
    /// <summary>Number of pieces per rarity, from one star to five stars.</summary>
    public List<uint> Pieces { get; init; } = [];
    public uint Weight { get; init; }
}
