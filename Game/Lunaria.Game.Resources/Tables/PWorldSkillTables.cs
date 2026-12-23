namespace Lunaria.Game.Resources.Tables;

public enum WorldSkillTreeKind : uint
{
    LockPicking = 1,
    HorseMountSkill = 2
}

public enum WorldSkillEffect
{
    LockPinDurability = 1,
    UnlockPin,
    PinCount,
    AutoUnlock,
    PinBreakNoConsume,
    AbilityUnlock,
    SweetSpotRange,
    ReduceDurability,
    SweetSpotHint,
    HorseGroundMoveSpeed,
    HorseGroundSprintSpeed,
    HorseGroundStaminaMax,
    HorseGroundStaminaCostSpeed,
    HorseGroundStaminaRecoverySpeed,
    HorseFlyingMoveSpeed,
    HorseFlyingSprintSpeed,
    HorseFlyingStaminaMax,
    HorseFlyingStaminaCostSpeed,
    HorseUnlockRiding,
    HorseUnlockRunningMount,
    HorseUnlockWindDuct,
    HorseUnlockStraightSprintNoStamina,
    HorseStraightSprintNoStaminaRequiredTime,
    HorseStraightSprintNoStaminaDuration,
    HorseStraightSprintNoStaminaCooldown,
    HorseUnlockStationaryStaminaRecovery,
    HorseUnlockMountedObservation,
    HorseUnlockMountedPickupRange,
    HorseUnlockDrift,
    HorseUnlockDriftStaminaRecovery,
    HorseUnlockDriftShortSprint,
    HorseUnlockPostObstacleSpeedBoost,
    HorsePostObstacleSpeedBoostValue,
    HorsePostObstacleSpeedBoostDuration,
    HorseUnlockWindDuctStaminaRecovery,
    HorseUnlockStationaryTakeoff,
    HorseStationaryTakeoffStaminaCost,
    HorseStationaryTakeoffCooldown,
    HorseUnlockAirDoubleTakeoff,
    HorseAirTakeoffCount
}

public enum SkillPrerequisiteRelation : uint
{
    Or = 0,
    And = 1
}

public enum LockDifficulty
{
    Easy = 1,
    Normal,
    Hard,
    Master,
    Free
}

public enum LockPinQuality
{
    Common = 1,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

[GameTable("P_WorldSkillTreeNodeTable.json", Root = "P_WorldSkillTreeNodeTable")]
public sealed record PWorldSkillTreeNodeTable : TableRow
{
    public uint Id { get; init; }
    public WorldSkillTreeKind TreeType { get; init; }
    public List<uint> PrerequisiteIds { get; init; } = [];
    public List<uint> PrerequisiteLevels { get; init; } = [];
    public SkillPrerequisiteRelation PrerequisiteRelation { get; init; }
    public uint NodeUnlockCondition { get; init; }
}

[GameTable("P_WorldSkillTreeNodeLevelTable.json", Root = "P_WorldSkillTreeNodeLevelTable")]
public sealed record PWorldSkillTreeNodeLevelTable : TableRow
{
    public uint Id { get; init; }
    public uint NodeId { get; init; }
    public uint Level { get; init; }
    public uint CostPoints { get; init; }
    public List<string> CostItems { get; init; } = [];
    public List<string> CostCoin { get; init; } = [];
    public List<WorldSkillEffect> EffectType { get; init; } = [];
    public List<string> EffectParams { get; init; } = [];
}

[GameTable("P_LockPinTable.json", Root = "P_LockPinTable")]
public sealed record PLockPinTable : TableRow
{
    public uint Id { get; init; }
    public LockPinQuality Quality { get; init; }
    public uint MaxDurability { get; init; }
    public uint MaxCount { get; init; }
    public uint RecoverInterval { get; init; }
}

[GameTable("P_LockPickingLevelTable.json", Root = "P_LockPickingLevelTable")]
public sealed record PLockPickingLevelTable : TableRow
{
    public uint Id { get; init; }
    public uint ExpRequired { get; init; }
    public uint TalentPointReward { get; init; }
}

[GameTable("P_LockInstanceTable.json", Root = "P_LockInstanceTable")]
public sealed record PLockInstanceTable : TableRow
{
    public uint Id { get; init; }
    public LockDifficulty Difficulty { get; init; }
    public bool IsConsumeLockPin { get; init; }
}

[GameTable("P_LockDifficultyTable.json", Root = "P_LockDifficultyTable")]
public sealed record PLockDifficultyTable : TableRow
{
    public uint Id { get; init; }
    public LockDifficulty Difficulty { get; init; }
    public List<string> Reward { get; init; } = [];
}
