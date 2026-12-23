using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

public enum BalatroItemType : uint
{
    Joker = 1,
    Planet,
    Tarot,
    Package,
    Poker,
    Spectral
}

public enum BalatroEdition : uint
{
    Normal = 1,
    Foil,
    Holographic,
    Polychrome,
    Negative
}

public enum BalatroHand : uint
{
    FlushFive = 1,
    FlushHouse,
    FiveOfAKind,
    StraightFlush,
    FourOfAKind,
    FullHouse,
    Flush,
    Straight,
    ThreeOfAKind,
    TwoPair,
    Pair,
    HighCard,
    RoyalFlush
}

public enum BalatroTarot : uint
{
    TheHermit = 4
}

public enum BalatroSpectral : uint
{
    Familiar = 1,
    Grim,
    Incantation,
    Immolate,
    Wraith,
    BlackHole
}

public enum BalatroPlayerEffect
{
    Rosy = 1,
    Alf,
    Lorin,
    Bentham,
    Argos,
    Gratia
}

public enum BalatroJokerQuality
{
    Common = 1,
    Uncommon,
    Rare,
    Legendary
}

[JsonConverter(typeof(JsonStringEnumConverter<BalatroConstant>))]
public enum BalatroConstant
{
    ShopRefreshCost,
    ShopRefreshCostAdd,
    InitialMoney,
    MoneyProfit,
    LeftHandsReward,
    InitialHands,
    InitialDiscards,
    HandLimit,
    MaxJokerSlots,
    MaxConsumableSlots,
    RepeatedDropID,
    RepeatedStaminaCost,
    GlassCardBreakChance,
    FoilChips,
    HolographicMult,
    PolychromeMult,
    NegativeSlot,
    BattlePassId,
    AddGoldMax,
    MoneyPointMax,
    MaxNegative
}

[GameTable("P_BalatroConst.json", Root = "P_BalatroConst")]
public sealed record PBalatroConst : TableRow
{
    public uint Id { get; init; }
    public BalatroConstant Key { get; init; }
    public string Value { get; init; } = "";
}

[GameTable("P_BalatroPVELevelTable.json", Root = "P_BalatroPVELevelTable")]
public sealed record PBalatroPVELevelTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint FieldId { get; init; }
    public uint UnlockId { get; init; }
    public uint IntelCenterLevel { get; init; }
    public uint HellStartRoundIndex { get; init; }
    public List<string> Reward { get; init; } = [];
}

[GameTable("P_BalatroPVEFieldTable.json", Root = "P_BalatroPVEFieldTable")]
public sealed record PBalatroPVEFieldTable : TableRow
{
    public uint Id { get; init; }
    public uint FieldId { get; init; }
    public uint RoundIndex { get; init; }
    public uint GoalPoint { get; init; }
    public uint ShopId { get; init; }
    public uint FirstShopId { get; init; }
    public uint RepeatedDropNum { get; init; }
    public uint BattlePassExpNum { get; init; }
}

[GameTable("P_BalatroPlayerTable.json", Root = "P_BalatroPlayerTable")]
public sealed record PBalatroPlayerTable : TableRow
{
    public uint Id { get; init; }
    public uint IntelCenterLevel { get; init; }
    public uint LevelDiff { get; init; }
    public bool IsOpen { get; init; }
    public BalatroPlayerEffect Effect { get; init; }
    public List<string> EffectParam { get; init; } = [];
}

[GameTable("P_BalatroShopTable.json", Root = "P_BalatroShopTable")]
public sealed record PBalatroShopTable : TableRow
{
    public uint Id { get; init; }
    public uint ShopId { get; init; }
    public uint Slot1DropId { get; init; }
    public uint Slot2DropId { get; init; }
    public uint Slot3DropId { get; init; }
    public uint Slot4DropId { get; init; }
}

[GameTable("P_BalatroShopDropTable.json", Root = "P_BalatroShopDropTable")]
public sealed record PBalatroShopDropTable : TableRow
{
    public uint Id { get; init; }
    public uint DropId { get; init; }
    public BalatroItemType Type { get; init; }
    public uint Value { get; init; }
    public uint SkuId { get; init; }
    public List<uint> EditionValue { get; init; } = [];
    public List<uint> TagValue { get; init; } = [];
}

[GameTable("P_BalatroJokersTable.json", Root = "P_BalatroJokersTable")]
public sealed record PBalatroJokersTable : TableRow
{
    public uint Id { get; init; }
    public uint Type { get; init; }
    public BalatroJokerQuality Quality { get; init; }
    public List<uint> BuyPrice { get; init; } = [];
    public List<uint> SellPrice { get; init; } = [];
}

public abstract record BalatroConsumableRow : TableRow
{
    public uint Id { get; init; }
    public uint BuyPrice { get; init; }
    public uint SellPrice { get; init; }
}

[GameTable("P_BalatroPlanetsTable.json", Root = "P_BalatroPlanetsTable")]
public sealed record PBalatroPlanetsTable : BalatroConsumableRow;

[GameTable("P_BalatroTarotsTable.json", Root = "P_BalatroTarotsTable")]
public sealed record PBalatroTarotsTable : BalatroConsumableRow;
