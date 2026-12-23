namespace Lunaria.Game.Resources.Tables;

public enum HomeDecorationMountType
{
    None,
    Wall,
    Floor,
    Ceiling,
    Sofa,
    Bed,
    Table,
    Chair,
    Cabinet,
    AIButler,
    Flower,
    Vase,
    Planter,
    FloorMirror,
    WallMirror,
    Fireplace,
    CoffeeTable,
    Bench,
    TabletopDecor,
    FloorDecor,
    RoundRug,
    SquareRug,
    FloorLamp,
    TableLamp,
    PendantLamp,
    WallLamp,
    VerticalPainting,
    HorizontalPainting,
    LowCabinet,
    FloorShelf,
    WallShelf,
    FoldingScreen,
    Vanity,
    Bathtub,
    CoatRack,
    Cooktop,
    Curtain,
    NpcInvite
}

public enum HomeDecorationSizeType
{
    None,
    XS,
    S,
    M,
    L,
    XL,
    XXL,
    XXXL
}

public enum HomeDecorationInteractionActionType
{
    None,
    Action,
    Scenario,
    ChangeItem,
    ButlerSkillRewardUI
}

[GameTable("P_HomeDecorationMapTable.json", Root = "P_HomeDecorationMapTable")]
public sealed record PHomeDecorationMapTable : TableRow
{
    public uint Id { get; init; }
    public ulong MapId { get; init; }
    public List<uint> SlotIds { get; init; } = [];
}

[GameTable("P_HomeDecorationSlotTable.json", Root = "P_HomeDecorationSlotTable")]
public sealed record PHomeDecorationSlotTable : TableRow
{
    public uint Id { get; init; }
    public uint DefaultDecorationItemId { get; init; }
    public List<HomeDecorationMountType> MountType { get; init; } = [];
}

[GameTable("P_HomeDecorationItemTable.json", Root = "P_HomeDecorationItemTable")]
public sealed record PHomeDecorationItemTable : TableRow
{
    public uint Id { get; init; }
    public uint SourceConfigId { get; init; }
    public List<uint> CharacterIds { get; init; } = [];
    public uint Affinity { get; init; }
    public HomeDecorationMountType MountType { get; init; }
    public HomeDecorationSizeType SizeType { get; init; }
    public List<uint> ContainerSlotIds { get; init; } = [];
}

[GameTable("C_HomeDecorationSoftTable.json", Root = "C_HomeDecorationSoftTable")]
public sealed record CHomeDecorationSoftTable : TableRow
{
    public uint Id { get; init; }
    public HomeDecorationMountType MountType { get; init; }
    public HomeDecorationInteractionActionType InteractionActionType { get; init; }
    public List<uint> InteractionAllowCharacterIds { get; init; } = [];
    public List<uint> InteractionForbiddenCharacterIds { get; init; } = [];
}

[GameTable("P_HomeDecorationContainerSlot.json", Root = "P_HomeDecorationContainerSlot")]
public sealed record PHomeDecorationContainerSlot : TableRow
{
    public uint Id { get; init; }
    public HomeDecorationSizeType SizeType { get; init; }
    public List<HomeDecorationMountType> MountTypes { get; init; } = [];
}
