namespace Lunaria.Game.Resources;

public enum DungeonKind : uint
{
    Resource = 1,
    Week = 2,
    Abyss = 3,
    WorldBoss = 4,
    ZombieWave = 5,
    SBoss = 6,
    ResourceRush = 7,
    AbyssRush = 8,
    WorldLevelBoss = 9,
    WorldRepeatable = 10,
    WorldSpecialTime = 11,
    CharacterTutorial = 12,
    CharacterTrial = 13,
    House = 14
}

public enum DungeonLimit : uint
{
    None = 1,
    Week = 2,
    Day = 3
}

public enum DungeonRewardMethod : uint
{
    Direct = 1,
    Interact = 2
}

public enum DungeonTeamType : uint
{
    BigWorld = 1,
    WorldDungeon = 2,
    Current = 3,
    ConfigTeam = 4
}
