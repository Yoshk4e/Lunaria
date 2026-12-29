namespace Lunaria.Game.Resources.Tables;

[GameTable("P_AffinityAssistantPos.json", Root = "P_AffinityAssistantPos")]
public sealed record PAffinityAssistantPos : TableRow
{
    public uint Id { get; init; }
    public bool Temporary { get; init; }
}

[GameTable("P_AffinityLevel.json", Root = "P_AffinityLevel")]
public sealed record PAffinityLevel : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint Level { get; init; }
    public uint Exp { get; init; }
    public uint BreakTaskId { get; init; }
    public uint Stage { get; init; }
    public List<uint> UnlockAnimation { get; init; } = [];
    public List<uint> UnlockLocationId { get; init; } = [];
    public List<uint> UnlockAppointment { get; init; } = [];
    public List<uint> UnlockIntel { get; init; } = [];
    public List<uint> UnlockVoices { get; init; } = [];
    public List<string> Reward { get; init; } = [];
}

public enum AffinityConstant
{
    MaxGiftLimitPerCharacter = 1,
    MaxGiftLimitAllCharacter,
    ReturnGiftAffinityThreshold,
    ReturnGiftDropId,
    EfficiencyUpAffinityThreshold,
    EfficiencyExtraGiftCount,
    EfficiencyExtraGainRate,
    MaxLevelLimit,
    DailyMaxEventAffinityValue,
    CommonCoupleActionId,
    InviteDailyCount
}

[GameTable("P_AffinityCommon.json", Root = "P_AffinityCommon")]
public sealed record PAffinityCommon : TableRow
{
    public uint Id { get; init; }
    public AffinityConstant Key { get; init; }
    public uint Value { get; init; }
}

[GameTable("P_AffinityGift.json", Root = "P_AffinityGift")]
public sealed record PAffinityGift : TableRow
{
    public uint Id { get; init; }
    public uint BasicValue { get; init; }
    public uint ExtraValue { get; init; }
    public List<uint> PreferCharacters { get; init; } = [];
    public List<uint> LimitCharacters { get; init; } = [];
}

[GameTable("C_AffinityCharacterBaseInfo.json", Root = "C_AffinityCharacterBaseInfo")]
public sealed record CAffinityCharacterBaseInfo : TableRow
{
    public uint Id { get; init; }
    public float RevealId { get; init; }
}

[GameTable("P_TextMaskTable.json", Root = "P_TextMaskTable")]
public sealed record PTextMaskTable : TableRow
{
    public uint Id { get; init; }
    public uint MaskGroupId { get; init; }
    public List<uint> UnlockConditionTableKey { get; init; } = [];
}

public enum AffinityEventType
{
    PoiTaskFinished = 1,
    WorldBattle,
    Collect,
    OpenChest,
    Chat,
    DiningVenue,
    CaseSimulation,
    RealEstate,
    CharacterUpgrade,
    CharacterEvolution,
    MotiveUsage,
    StudyMethods,
    EquipmentSet,
    StarActivate,
    SetAsAssistant,
    ReplyLetter,
    CoupleAction,
    DungeonTypeId,
    DungeonId,
    MeetDay,
    AffinityStageUp,
    FirstReturnGift,
    CompanionMilestone,
    DateTaskFinished,
    Souvenir,
    CharacterTask,
    LetterReceived
}

public enum AffinityEventLimit
{
    NoLimit = 1,
    Daily,
    Lifetime
}

public enum AffinityEventTarget
{
    SingleCharacter = 1,
    Teams
}

[GameTable("P_AffinityEvent.json", Root = "P_AffinityEvent")]
public sealed record PAffinityEvent : TableRow
{
    public uint Id { get; init; }
    public AffinityEventType Event { get; init; }
    public AffinityEventTarget Target { get; init; }
    public uint AffinityValue { get; init; }
    public AffinityEventLimit LimitType { get; init; }
    public uint LimitValue { get; init; }
    public uint IsRecord { get; init; }
    public List<uint> RecordArgs { get; init; } = [];
    public List<ulong> IntArgs { get; init; } = [];
}

[GameTable("C_AffinityEvent.json", Root = "C_AffinityEvent")]
public sealed record CAffinityEvent : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public AffinityEventType Event { get; init; }
    public string Titles { get; init; } = "";
}

public enum AffinityAnimationType : uint { Single = 1, Couple = 2 }

public enum RomanticDateInteractionType : uint { None, Waiting, Follow, HoldHand, RelyOn, SeqPerform }

[GameTable("C_AffinityAnimation.json", Root = "C_AffinityAnimation")]
public sealed record CAffinityAnimation : TableRow
{
    public uint Id { get; init; }
    public AffinityAnimationType AnimType { get; init; }
    public RomanticDateInteractionType InteractionType { get; init; }
}

[GameTable("P_AffinityInteractionReward.json", Root = "P_AffinityInteractionReward")]
public sealed record PAffinityInteractionReward : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint CoupleActionId { get; init; }
    public uint MemoirPhotoId { get; init; }
    public List<uint> DateTaskId { get; init; } = [];
    public List<string> SubDateTaskId { get; init; } = [];
    public List<uint> UnlockTaskId { get; init; } = [];
    public List<string> DateReward { get; init; } = [];
    public uint TaskMemoirPhotoId { get; init; }
}
