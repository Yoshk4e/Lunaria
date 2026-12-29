namespace Lunaria.Game.Resources.Tables;

public enum WantedModeType : uint
{
    BionicPilot = 1,
    HilbertHotel = 2
}

[GameTable("P_WantedPosterTable.json", Root = "P_WantedPosterTable")]
public record PWantedPosterTable : TableRow
{
    public uint Id { get; init; }
    public uint Group { get; init; }
    public ulong MapId { get; init; }
    public WantedModeType WantedMode { get; init; }
    public uint OptionalAwardCost { get; init; }
    public uint CurrencyId { get; init; }
    public uint UnlockCondition { get; init; }
    public List<uint> GemLimit { get; init; } = [];
    public uint TreeId { get; init; }
    public uint BlackboardGroupId { get; init; }
}

[GameTable("P_WantedPosterEntryTable.json", Root = "P_WantedPosterEntryTable")]
public record PWantedPosterEntryTable : TableRow
{
    public uint Id { get; init; }
    public uint WantedPosterId { get; init; }
    public uint Difficulty { get; init; }
    public uint FristRouteId { get; init; }
    public uint NormalRouteId { get; init; }
    /// <summary>Required finish-event ID, or 0 for an unlocked difficulty.</summary>
    public uint UnlockCondition { get; init; }
    public uint FirstAward { get; init; }
    public uint OptionalAward { get; init; }
    public uint ChooseDropId { get; init; }
    public uint ChooseCnt { get; init; }
    public uint ExpAwardDisplay { get; init; }
    public uint RecommendLevel { get; init; }
    public List<uint> InitialAward { get; init; } = [];
    public uint WpGemGroup { get; init; }
    public uint EndlessMax { get; init; }
}

/// <summary>Each pool offers an event for the next step.</summary>
[GameTable("P_WantedPosterProcessTable.json", Root = "P_WantedPosterProcessTable")]
public record PWantedPosterProcessTable : TableRow
{
    public uint Id { get; init; }
    public uint RouteId { get; init; }
    public uint StepCount { get; init; }
    public List<uint> Pool { get; init; } = [];
    public uint StepType { get; init; }
    public uint WantedEventType { get; init; }
    public uint AwardType { get; init; }
}

[GameTable("P_WantedPosterEventTable.json", Root = "P_WantedPosterEventTable")]
public record PWantedPosterEventTable : TableRow
{
    public uint Id { get; init; }
    public uint WantedEventType { get; init; }
    public uint RoomId { get; init; }
    public uint DoorNpcId { get; init; }
    public List<uint> StepStartAdd { get; init; } = [];
    public List<uint> EventFinishAdd { get; init; } = [];
    public List<uint> EventFinishRemove { get; init; } = [];
    public List<uint> EventFinishAward { get; init; } = [];
}

[GameTable("P_WPRoomTable.json", Root = "P_WPRoomTable")]
public record PWPRoomTable : TableRow
{
    public uint Id { get; init; }
    public uint RoomId { get; init; }
    public uint Index { get; init; }
    public string BirthPos { get; init; } = "";
    public string BirthRotation { get; init; } = "";
}

[GameTable("P_WantedPosterStepCountTable.json", Root = "P_WantedPosterStepCountTable")]
public record PWantedPosterStepCountTable : TableRow
{
    public uint Id { get; init; }
    public uint EntryId { get; init; }
    public uint StepCount { get; init; }
    public List<string> Award { get; init; } = [];
    public uint MonsterLevel { get; init; }
}

[GameTable("P_WantedPosterNPC.json", Root = "P_WantedPosterNPC")]
public record PWantedPosterNPC : TableRow
{
    public uint Id { get; init; }
    public uint NpcType { get; init; }
    /// <summary>Shop, adventure, or battlefield ID, depending on the NPC type.</summary>
    public uint Params { get; init; }
    public uint ExtraParam1 { get; init; }
    public uint ExtraParam2 { get; init; }
}

[GameTable("P_WantedPosterBlessTable.json", Root = "P_WantedPosterBlessTable")]
public record PWantedPosterBlessTable : TableRow
{
    public uint Id { get; init; }
    /// <summary>1 blue, 2 purple, 3 gold, 4 special.</summary>
    public uint BlessType { get; init; }
    /// <summary>Bond requirements as "bondId=count" strings.</summary>
    public List<string> Bond { get; init; } = [];
    public List<uint> Effect { get; init; } = [];
    public uint LockType { get; init; }
    public uint LockParam { get; init; }
    /// <summary>The cards written for one character name it here.</summary>
    public WantedTeamLimit TeamLimitType { get; init; }
    public List<uint> TeamLimitParam { get; init; } = [];
}

[GameTable("P_WantedPosterBlessBondTable.json", Root = "P_WantedPosterBlessBondTable")]
public record PWantedPosterBlessBondTable : TableRow
{
    public uint Id { get; init; }
    /// <summary>1 main, 2 deputy.</summary>
    public uint BondType { get; init; }
    public List<uint> Bond { get; init; } = [];
    /// <summary>Battle effects by level, in the same order as Bond.</summary>
    public List<string> Effect { get; init; } = [];
}

[GameTable("P_WantedPosterRelicTable.json", Root = "P_WantedPosterRelicTable")]
public record PWantedPosterRelicTable : TableRow
{
    public uint Id { get; init; }
    public uint LockType { get; init; }
    public uint LockParam { get; init; }
    public uint Quality { get; init; }
    public List<uint> RelicEffect { get; init; } = [];
}

[GameTable("P_WantedPosterCreatureTable.json", Root = "P_WantedPosterCreatureTable")]
public record PWantedPosterCreatureTable : TableRow
{
    public uint Id { get; init; }
    public uint SilverCreatureId { get; init; }
    public uint Quality { get; init; }
    /// <summary>The schema defines this as the sale or replacement refund, not the purchase price.</summary>
    public uint Price { get; init; }
    public uint UnlockCondition { get; init; }
    public uint LevelUpId { get; init; }
    public List<uint> AffixIdList { get; init; } = [];
    public List<string> CreatureWeightAmend { get; init; } = [];
}

[GameTable("P_WantedPosterRevive.json", Root = "P_WantedPosterRevive")]
public record PWantedPosterRevive : TableRow
{
    public uint Id { get; init; }
    public uint Type { get; init; }
}

/// <summary>Shop presentation type and groupId=count entries from P_WPShop.</summary>
[GameTable("P_WantedPosterShop.json", Root = "P_WantedPosterShop")]
public record PWantedPosterShop : TableRow
{
    public uint Id { get; init; }
    public uint Type { get; init; }
    public List<string> Param { get; init; } = [];
}

public enum WantedShopResource : uint
{
    Bless = 1,
    Relic = 2,
    Creature = 3,
    Gem = 4
}

public enum WantedSwitchValue : uint
{
    Disabled = 0,
    Enabled = 1
}

[GameTable("P_WPSwitch.json", Root = "P_WPSwitch")]
public sealed record PWPSwitch : TableRow
{
    public uint Id { get; init; }
    public WantedShopResource ShopType { get; init; }
    public WantedSwitchValue DefaultValue { get; init; }
}

[GameTable("P_WPShop.json", Root = "P_WPShop")]
public record PWPShop : TableRow
{
    public uint Id { get; init; }
    public WantedShopResource ShopType { get; init; }
    public uint Group { get; init; }
    public uint ResourceId { get; init; }
    public uint LimitNum { get; init; }
    public uint CostNum { get; init; }
}

[GameTable("P_WPAdventureTable.json", Root = "P_WPAdventureTable")]
public record PWPAdventureTable : TableRow
{
    public uint Id { get; init; }
    public uint ContentHeadId { get; init; }
}

[GameTable("P_WPAdvContentTable.json", Root = "P_WPAdvContentTable")]
public record PWPAdvContentTable : TableRow
{
    public uint Id { get; init; }
    public uint AdventureId { get; init; }
    public WantedAdventureContentType Type { get; init; }
    public List<uint> DialogId { get; init; } = [];
    public List<uint> NextDialogId { get; init; } = [];
}

public enum WantedAdventureContentType : uint
{
    Dialog = 1,
    Choice = 2
}

[GameTable("P_WPAdvDialogTable.json", Root = "P_WPAdvDialogTable")]
public record PWPAdvDialogTable : TableRow
{
    public uint Id { get; init; }
    public uint NextId { get; init; }
    public uint SpeakerType { get; init; }
}

[GameTable("P_WPAdvOptionTable.json", Root = "P_WPAdvOptionTable")]
public record PWPAdvOptionTable : TableRow
{
    public uint Id { get; init; }
    public uint SuccessNextContentId { get; init; }
    public uint FailNextContentId { get; init; }
    public uint BattleNpcId { get; init; }
    public List<uint> OptionEffect { get; init; } = [];
}

public enum WantedAdventureOptionResult
{
    Success,
    Failure
}

[GameTable("P_WantedPosterConfig.json", Root = "P_WantedPosterConfig")]
public record PWantedPosterConfig : TableRow
{
    public uint Id { get; init; }
    public WantedConstant Key { get; init; }
    public string Value { get; init; } = "";
}

[GameTable("P_WantedPosterEffect.json", Root = "P_WantedPosterEffect")]
public record PWantedPosterEffect : TableRow
{
    public uint Id { get; init; }
    public WantedEffectType EffectType { get; init; }
    public uint ExcuteCount { get; init; }
    public uint Probability { get; init; }
    public WantedEffectTrigger Trigger { get; init; }
    public uint ConditionType { get; init; }
    public string ConditionParam { get; init; } = "";
    public string EffectParam { get; init; } = "";
}
