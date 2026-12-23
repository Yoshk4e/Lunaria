namespace Lunaria.Game.Resources.Tables;

public enum CompendiumKind
{
    Equipment = 1,
    Book,
    Observation,
    WantedBless,
    WantedGem,
    WantedRelic,
    WantedStory,
    WantedAdventure,
    Gossip
}

public enum ObservationKind
{
    WithoutCondition = 1,
    Invisible,
    Tag
}

[GameTable("P_NPCInteractDispatchTable.json", Root = "P_NPCInteractDispatchTable")]
public sealed record PNpcInteractDispatchTable : TableRow
{
    public ulong Id { get; init; }
    public List<uint> CompendiumList { get; init; } = [];
    public uint DropId { get; init; }
}

[GameTable("P_CompendiumTypeTable.json", Root = "P_CompendiumTypeTable")]
public sealed record PCompendiumTypeTable : TableRow
{
    public uint Id { get; init; }
    public CompendiumKind CompendiumType { get; init; }
}

[GameTable("P_CompendiumContentTable.json", Root = "P_CompendiumContentTable")]
public sealed record PCompendiumContentTable : TableRow
{
    public uint Id { get; init; }
    public uint CompendiumTypeId { get; init; }
    public CompendiumKind ContentType { get; init; }
    public List<uint> ContentParam { get; init; } = [];
}

[GameTable("P_CompendiumAwardTable.json", Root = "P_CompendiumAwardTable")]
public sealed record PCompendiumAwardTable : TableRow
{
    public uint Id { get; init; }
    public CompendiumKind CompendiumId { get; init; }
    public uint Target { get; init; }
    public List<string> Award { get; init; } = [];
}

[GameTable("P_UrbanMemoryTable.json", Root = "P_UrbanMemoryTable")]
public sealed record PUrbanMemoryTable : TableRow
{
    public uint Id { get; init; }
    public uint ItemExp { get; init; }
    public List<uint> SubmitItemGroup { get; init; } = [];
}

[GameTable("P_UrbanMemoryLevelGroupTable.json", Root = "P_UrbanMemoryLevelGroupTable")]
public sealed record PUrbanMemoryLevelGroupTable : TableRow
{
    public ulong Id { get; init; }
    public uint UrbanMemoryId { get; init; }
    public uint UrbanMemoryLevel { get; init; }
    public uint LevelExp { get; init; }
    public List<string> LevelRewardItem { get; init; } = [];
}

[GameTable("P_ObserveCollectionTable.json", Root = "P_ObserveCollectionTable")]
public sealed record PObserveCollectionTable : TableRow
{
    public uint Id { get; init; }
    public ObservationKind ObserveCollectionType { get; init; }
    public ulong UrbanMemoryLevelGroupId { get; init; }
    public List<string> RewardItem { get; init; } = [];
    public List<uint> ObserveExp { get; init; } = [];
    public ulong RegionId { get; init; }
    public ulong SubregionId { get; init; }
}
