using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources;

[JsonConverter(typeof(JsonStringEnumConverter<CreateRoleConstant>))]
public enum CreateRoleConstant
{
    InitialPhase,
    NameLengthLimit,
    NameNumberLengthLimit,
    SensitiveWordTimeoutSeconds,
    PuzzleID,
    PreScenarioID,
    PostScenarioID_Male,
    PostScenarioID_Female,
    NextMapID,
    Tips_NameTooLong,
    Tips_NameNumberTooLong,
    Tips_InvalidWord,
    Tips_SensitiveWord,
    Tips_SensitiveWordTimeout,
    Tips_DuplicatedName
}

[JsonConverter(typeof(JsonStringEnumConverter<GemConstant>))]
public enum GemConstant
{
    MaxGemPerCharacter,
    GemCost
}

[JsonConverter(typeof(JsonStringEnumConverter<EquipmentConstant>))]
public enum EquipmentConstant
{
    EquipmentSlotMax,
    MainEquipmentSlot,
    MainEquipmentRefineCostCountMax,
    MainEquipmentRefineCostItemID,
    MainEquipmentRefineCostMoneyType,
    MainEquipmentRefineCostMoneyCount,
    MainEquipmentRefineLevelMax,
    MainEquipmentEnchantCostItemID,
    MainEquipmentEnchantCostItemCount,
    MainEquipmentEnchantRecycleRate,
    MainEquipmentEnchantCostMoneyType,
    MainEquipmentEnchantCostMoneyCount,
    MainAttributeCountMax,
    SubAttributeCountMax,
    MainEquipmentEnchantSlotCountMax,
    MainEquipmentEnchantSubsistenceAllowance,
    SubEquipmentRefineCostCountMax,
    SubEquipmentRefineCostItemID,
    SubEquipmentRefineCostMoneyType,
    SubEquipmentRefineCostMoneyCount,
    SubEquipmentRefineLevelMax
}

[JsonConverter(typeof(JsonStringEnumConverter<MotiveConstant>))]
public enum MotiveConstant
{
    LevelMin,
    LevelUpCurrencyID,
    LevelUpItemID1,
    LevelUpItemID2,
    LevelUpItemID3,
    LevelUpItemID4,
    SSRExp,
    SRExp,
    RExp,
    ExpRecycleRate,
    BreakLevelMin,
    BreakUpCurrencyID,
    RefineMin,
    AutoLockRare,
    CostCountMax,
    SkinRewardBreakLevel
}

[JsonConverter(typeof(JsonStringEnumConverter<DecomposeConstant>))]
public enum DecomposeConstant
{
    EquipExpItems,
    EquipCoinItem,
    MaxDecomposeCount
}

[JsonConverter(typeof(JsonStringEnumConverter<CharacterConstant>))]
public enum CharacterConstant
{
    CurrencyID,
    LevelUpItemID1,
    LevelUpItemID2,
    LevelUpItemID3,
    LevelUpItemID4,
    MaxConstellationLevel,
    FemaleMainCharacterID,
    MaleMainCharacterID
}

[JsonConverter(typeof(JsonStringEnumConverter<WantedConstant>))]
public enum WantedConstant
{
    RuleID,
    CreatureMaxCount,
    ReviveMaxHp,
    GemEvolutionListLength,
    GemMergeListLength,
    ShopEventWaitTime,
    CreditItemId,
    WantedStaminaWeekFreeCnt,
    DefaultCostAbnElem,
    StoreJump
}

[JsonConverter(typeof(JsonStringEnumConverter<ServerGlobalConstant>))]
public enum ServerGlobalConstant
{
    DefaultCharacter,
    SatietyLimit,
    StaminaRegenMax,
    MaxStamina,
    StaminaRegenInterval,
    MaxSilverCreatureCost,
    MaxSilverCreatureNum,
    LaunchDate,
    ExposeHighDropLimit,
    UnlockCollectionRange,
    MailMaxSaveCount,
    MaxBagCell,
    BagFullMailID
}
