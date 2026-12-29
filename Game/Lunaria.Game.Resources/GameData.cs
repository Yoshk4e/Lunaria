using Lunaria.Game.Resources.Tables;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lunaria.Game.Resources;

/// <summary>
/// Use Binary/Server tables, but take DefaultMap from the client build so the prologue starts on the right map.
/// </summary>
public sealed class GameData(string assetsDir, ILogger<GameData>? logger = null) : IHostedService
{
    internal readonly Dictionary<string, CSettingConfig> CSettingConfig = [];
    internal readonly Dictionary<string, CWorldData> CWorldData = [];
    internal readonly Dictionary<string, PVehicleTable> PVehicleTable = [];
    internal readonly Dictionary<string, PHorseRaceTrack> PHorseRaceTrack = [];
    internal readonly Dictionary<string, PHorseRaceConstConfig> PHorseRaceConstConfig = [];
    internal readonly Dictionary<string, CHorseRacingTable> CHorseRacingTable = [];
    internal readonly Dictionary<string, CHorseRaceTrack> CHorseRaceTrack = [];
    internal readonly Dictionary<string, PVehicleSkinTable> PVehicleSkinTable = [];
    internal readonly Dictionary<string, PHouseInteriorButlerTable> PHouseInteriorButlerTable = [];
    internal readonly Dictionary<string, PHouseInteriorTable> PHouseInteriorTable = [];
    internal readonly Dictionary<string, PHouseInteriorTaskTable> PHouseInteriorTaskTable = [];
    internal readonly Dictionary<string, PNewbieTable> PNewbieTable = [];
    internal readonly Dictionary<string, PBalatroConst> PBalatroConst = [];
    internal readonly Dictionary<string, PAbyssTable> PAbyssTable = [];
    internal readonly Dictionary<string, PAffixBlackboard> PAffixBlackboard = [];
    internal readonly Dictionary<string, COutsideAttributeSourceTable> COutsideAttributeSourceTable = [];
    internal readonly Dictionary<string, PChatConstConfig> PChatConstConfig = [];
    internal readonly Dictionary<string, PFriendConstConfig> PFriendConstConfig = [];
    internal readonly Dictionary<string, CChatEmojiTable> CChatEmojiTable = [];
    internal readonly Dictionary<string, PAbyssLayerTable> PAbyssLayerTable = [];
    internal readonly Dictionary<string, PAbyssRoomTable> PAbyssRoomTable = [];
    internal readonly Dictionary<string, PAbyssRewardTable> PAbyssRewardTable = [];
    internal readonly Dictionary<string, PAbyssTargetTaskTable> PAbyssTargetTaskTable = [];
    internal readonly Dictionary<string, PChallengeStageActivityConfig> PChallengeStageActivityConfig = [];
    internal readonly Dictionary<string, PChallengeStageActivityLevel> PChallengeStageActivityLevel = [];
    internal readonly Dictionary<string, PChallengeStageActivityReward> PChallengeStageActivityReward = [];
    internal readonly Dictionary<string, PBalatroPVELevelTable> PBalatroPVELevelTable = [];
    internal readonly Dictionary<string, PBalatroPVEFieldTable> PBalatroPVEFieldTable = [];
    internal readonly Dictionary<string, PBalatroPlayerTable> PBalatroPlayerTable = [];
    internal readonly Dictionary<string, PBalatroShopTable> PBalatroShopTable = [];
    internal readonly Dictionary<string, PBalatroShopDropTable> PBalatroShopDropTable = [];
    internal readonly Dictionary<string, PBalatroJokersTable> PBalatroJokersTable = [];
    internal readonly Dictionary<string, PBalatroPlanetsTable> PBalatroPlanetsTable = [];
    internal readonly Dictionary<string, PBalatroTarotsTable> PBalatroTarotsTable = [];
    internal readonly Dictionary<string, PNewbieStageTable> PNewbieStageTable = [];
    internal readonly Dictionary<string, PActivityTaskTable> PActivityTaskTable = [];
    internal readonly Dictionary<string, PActivityTaskGroupTable> PActivityTaskGroupTable = [];
    internal readonly Dictionary<string, PHouseInteriorChapterTable> PHouseInteriorChapterTable = [];
    internal readonly Dictionary<string, PHomeDecorationMapTable> PHomeDecorationMapTable = [];
    internal readonly Dictionary<string, PHomeDecorationSlotTable> PHomeDecorationSlotTable = [];
    internal readonly Dictionary<string, PHomeDecorationItemTable> PHomeDecorationItemTable = [];
    internal readonly Dictionary<string, CHomeDecorationSoftTable> CHomeDecorationSoftTable = [];
    internal readonly Dictionary<string, PAffinityLevel> PAffinityLevel = [];
    internal readonly Dictionary<string, PCompendiumTypeTable> PCompendiumTypeTable = [];
    internal readonly Dictionary<string, PItemComposeRecipeTable> PItemComposeRecipeTable = [];
    internal readonly Dictionary<string, PItemComposeCostTable> PItemComposeCostTable = [];
    internal readonly Dictionary<string, PDuctInstanceObject> PDuctInstanceObject = [];
    internal readonly Dictionary<string, PPuzzleInstanceTable> PPuzzleInstanceTable = [];
    internal readonly Dictionary<string, PHomeDecorationContainerSlot> PHomeDecorationContainerSlot = [];
    internal readonly Dictionary<string, CGameplayEntryTable> CGameplayEntryTable = [];
    internal readonly Dictionary<string, PFollowChannelTable> PFollowChannelTable = [];
    internal readonly Dictionary<string, PFollowAwardTable> PFollowAwardTable = [];
    internal readonly Dictionary<string, PCumulativeSignGiftTable> PCumulativeSignGiftTable = [];
    internal readonly Dictionary<string, PCumulativeSignGiftRewardTable> PCumulativeSignGiftRewardTable = [];
    internal readonly Dictionary<string, PBlindBoxTable> PBlindBoxTable = [];
    internal readonly Dictionary<string, PBlindBoxDropTable> PBlindBoxDropTable = [];
    internal readonly Dictionary<string, PBlindBoxConstTable> PBlindBoxConstTable = [];
    internal readonly Dictionary<string, PCoffeeStage> PCoffeeStage = [];
    internal readonly Dictionary<string, PCoffeeIngre> PCoffeeIngre = [];
    internal readonly Dictionary<string, PCoffeeAddIns> PCoffeeAddIns = [];
    internal readonly Dictionary<string, PMultiRewardActivityTable> PMultiRewardActivityTable = [];
    internal readonly Dictionary<string, PBigMonthCardPeriodTable> PBigMonthCardPeriodTable = [];
    internal readonly Dictionary<string, PBigMonthCardLevelTable1> PBigMonthCardLevelTable1 = [];
    internal readonly Dictionary<string, PBigMonthCardLevelTable2> PBigMonthCardLevelTable2 = [];
    internal readonly Dictionary<string, PBigMonthCardLevelTable3> PBigMonthCardLevelTable3 = [];
    internal readonly Dictionary<string, PBigMonthCardEventTable1> PBigMonthCardEventTable1 = [];
    internal readonly Dictionary<string, PBigMonthCardEventTable2> PBigMonthCardEventTable2 = [];
    internal readonly Dictionary<string, PBigMonthCardEventTable3> PBigMonthCardEventTable3 = [];
    internal readonly Dictionary<string, PBigMonthCardConstConfig> PBigMonthCardConstConfig = [];
    internal readonly Dictionary<string, PPurchaseRewardConfig> PPurchaseRewardConfig = [];
    internal readonly Dictionary<string, PHuntTable> PHuntTable = [];
    internal readonly Dictionary<string, PHuntStageTable> PHuntStageTable = [];
    internal readonly Dictionary<string, PHuntNodeTable> PHuntNodeTable = [];
    internal readonly Dictionary<string, PHuntRefreshBoardTable> PHuntRefreshBoardTable = [];
    internal readonly Dictionary<string, PHuntRefreshCostConfigTable> PHuntRefreshCostConfigTable = [];
    internal readonly Dictionary<string, PHuntRefreshWeightConfigTable> PHuntRefreshWeightConfigTable = [];
    internal readonly Dictionary<string, PHuntConstConfigTable> PHuntConstConfigTable = [];
    internal readonly Dictionary<string, PNewspaperMessage> PNewspaperMessage = [];
    internal readonly Dictionary<string, PNewspaperConst> PNewspaperConst = [];
    internal readonly Dictionary<string, CNewspaperMessage> CNewspaperMessage = [];
    internal readonly Dictionary<string, CNewspaperPublishFeedback> CNewspaperPublishFeedback = [];
    internal readonly Dictionary<string, PWorldSkillTreeNodeTable> PWorldSkillTreeNodeTable = [];
    internal readonly Dictionary<string, PWorldSkillTreeNodeLevelTable> PWorldSkillTreeNodeLevelTable = [];
    internal readonly Dictionary<string, PLockPinTable> PLockPinTable = [];
    internal readonly Dictionary<string, PLockPickingLevelTable> PLockPickingLevelTable = [];
    internal readonly Dictionary<string, PLockInstanceTable> PLockInstanceTable = [];
    internal readonly Dictionary<string, PLockDifficultyTable> PLockDifficultyTable = [];
    internal readonly Dictionary<string, PNpcInteractDispatchTable> PNpcInteractDispatchTable = [];
    internal readonly Dictionary<string, PCompendiumContentTable> PCompendiumContentTable = [];
    internal readonly Dictionary<string, PCompendiumAwardTable> PCompendiumAwardTable = [];
    internal readonly Dictionary<string, PUrbanMemoryTable> PUrbanMemoryTable = [];
    internal readonly Dictionary<string, PUrbanMemoryLevelGroupTable> PUrbanMemoryLevelGroupTable = [];
    internal readonly Dictionary<string, PObserveCollectionTable> PObserveCollectionTable = [];
    internal readonly Dictionary<string, PAffinityGift> PAffinityGift = [];
    internal readonly Dictionary<string, PAffinityAssistantPos> PAffinityAssistantPos = [];
    internal readonly Dictionary<string, CAffinityCharacterBaseInfo> CAffinityCharacterBaseInfo = [];
    internal readonly Dictionary<string, CAffinityAnimation> CAffinityAnimation = [];
    internal readonly Dictionary<string, PTextMaskTable> PTextMaskTable = [];
    internal readonly Dictionary<string, PAffinityCommon> PAffinityCommon = [];
    internal readonly Dictionary<string, PAffinityEvent> PAffinityEvent = [];
    internal readonly Dictionary<string, CAffinityEvent> CAffinityEvent = [];
    internal readonly Dictionary<string, PAffinityInteractionReward> PAffinityInteractionReward = [];
    internal readonly Dictionary<string, CAffinityInviteLocation> CAffinityInviteLocation = [];
    internal readonly Dictionary<string, PAffinityCharacterTask> PAffinityCharacterTask = [];
    internal readonly Dictionary<string, PLetters> PLetters = [];
    internal readonly Dictionary<string, PLetterReplyContent> PLetterReplyContent = [];
    internal readonly Dictionary<string, PHouseInteriorButlerSkillTable> PHouseInteriorButlerSkillTable = [];
    internal readonly Dictionary<string, PTaskAcceptTable> PTaskAcceptTable = [];
    internal readonly Dictionary<string, PTaskLocalVarQuestMain> PTaskLocalVarQuestMain = [];
    internal readonly Dictionary<string, PTaskLocalVarPOIQuest> PTaskLocalVarPOIQuest = [];
    internal readonly Dictionary<string, PTaskLocalVarWanted> PTaskLocalVarWanted = [];
    internal readonly Dictionary<string, PTaskLocalVarDailyTask> PTaskLocalVarDailyTask = [];
    internal readonly Dictionary<string, PTaskAcceptCond> PTaskAcceptCond = [];
    internal readonly Dictionary<string, PTaskAcceptCondType> PTaskAcceptCondType = [];
    internal readonly Dictionary<string, CSettingTypeDiscreteDisplay> CSettingTypeDiscreteDisplay = [];
    internal readonly Dictionary<string, CSettingTypeInputKeyDisplay> CSettingTypeInputKeyDisplay = [];
    internal readonly Dictionary<string, CCreateRoleConfig> CCreateRoleConfig = [];
    internal readonly Dictionary<string, PWPCreatureLevelTable> PWPCreatureLevelTable = [];
    internal readonly Dictionary<string, SWantedPosterEventPoolTable> SWantedPosterEventPoolTable = [];
    internal readonly Dictionary<string, PWPGem> PWPGem = [];
    internal readonly Dictionary<string, PWPGemPool> PWPGemPool = [];
    internal readonly Dictionary<string, PWPGemRecommend> PWPGemRecommend = [];
    internal readonly Dictionary<string, PWPCreatureFightAttrTable> PWPCreatureFightAttrTable = [];
    internal readonly Dictionary<string, PValidCodePointTable> PValidCodePointTable = [];
    internal readonly Dictionary<string, PNumberCodePointTable> PNumberCodePointTable = [];
    internal readonly Dictionary<string, PGameTimeTable> PGameTimeTable = [];
    internal readonly Dictionary<string, CNPCGroupTable> CNPCGroupTable = [];
    internal readonly Dictionary<string, CSubRegionConfigReadTarget> CSubRegionConfigReadTarget = [];
    internal readonly Dictionary<string, CSubRegionData> CSubRegionData = [];
    internal readonly Dictionary<string, CSystemIDTable> CSystemIDTable = [];
    internal readonly Dictionary<string, CTaskTaskUITable> CTaskTaskUITable = [];
    internal readonly Dictionary<string, CTaskTaskUITablePOI> CTaskTaskUITablePOI = [];
    internal readonly Dictionary<string, PAchievementTable> PAchievementTable = [];
    internal readonly Dictionary<string, PAchievementGroupTable> PAchievementGroupTable = [];
    internal readonly Dictionary<string, PAchievementCategoryTable> PAchievementCategoryTable = [];
    internal readonly Dictionary<string, PNewActivityTable> PNewActivityTable = [];
    internal readonly Dictionary<string, PBattleFieldRewardGroupTable> PBattleFieldRewardGroupTable = [];
    internal readonly Dictionary<string, PBattleFieldRewardTable> PBattleFieldRewardTable = [];
    internal readonly Dictionary<string, PBattlePass> PBattlePass = [];
    internal readonly Dictionary<string, PBattlePassLevel> PBattlePassLevel = [];
    internal readonly Dictionary<string, PBreakTemplateTable> PBreakTemplateTable = [];
    internal readonly Dictionary<string, PCaseClueTable> PCaseClueTable = [];
    internal readonly Dictionary<string, PCaseEvidenceTable> PCaseEvidenceTable = [];
    internal readonly Dictionary<string, PCaseStageTable> PCaseStageTable = [];
    internal readonly Dictionary<string, PCaseTable> PCaseTable = [];
    internal readonly Dictionary<string, CCaseClueUITable> CCaseClueUITable = [];
    internal readonly Dictionary<string, CCaseStageCluePlacement> CCaseStageCluePlacement = [];
    internal readonly Dictionary<string, CCaseStageTable> CCaseStageTable = [];
    internal readonly Dictionary<string, CCaseUITable> CCaseUITable = [];
    internal readonly Dictionary<string, CCaseConclusionAddButton> CCaseConclusionAddButton = [];
    internal readonly Dictionary<string, CCasePerform> CCasePerform = [];
    internal readonly Dictionary<string, PCharacterConstConfig> PCharacterConstConfig = [];
    internal readonly Dictionary<string, PCharacterSkillGroupTable> PCharacterSkillGroupTable = [];
    internal readonly Dictionary<string, PCharacterTable> PCharacterTable = [];
    internal readonly Dictionary<string, PCharacterSkinTable> PCharacterSkinTable = [];
    internal readonly Dictionary<string, PChargeTable> PChargeTable = [];
    internal readonly Dictionary<string, PNewChargeMoneyTable> PNewChargeMoneyTable = [];
    internal readonly Dictionary<string, PCollectionDropTable> PCollectionDropTable = [];
    internal readonly Dictionary<string, PCollectionSubRegionMapping> PCollectionSubRegionMapping = [];
    internal readonly Dictionary<string, PCollectionTable> PCollectionTable = [];
    internal readonly Dictionary<string, PStaminaExchangeTable> PStaminaExchangeTable = [];
    internal readonly Dictionary<string, PStaminaExchangeCostTable> PStaminaExchangeCostTable = [];
    internal readonly Dictionary<string, PCollectionRewardLimitTable> PCollectionRewardLimitTable = [];
    internal readonly Dictionary<string, PDailyMissionRewardTable> PDailyMissionRewardTable = [];
    internal readonly Dictionary<string, PDailyMissionTable> PDailyMissionTable = [];
    internal readonly Dictionary<string, PDevelopAttributeTable> PDevelopAttributeTable = [];
    internal readonly Dictionary<string, PDungeonsTypeTable> PDungeonsTypeTable = [];
    internal readonly Dictionary<string, PRepeatableDungeonsGroupTable> PRepeatableDungeonsGroupTable = [];
    internal readonly Dictionary<string, SDungeonDropTable> SDungeonDropTable = [];
    internal readonly Dictionary<string, SImplementDropTable> SImplementDropTable = [];
    internal readonly Dictionary<string, CFixedAttributeTable> CFixedAttributeTable = [];
    internal readonly Dictionary<string, PBreakLimitTable> PBreakLimitTable = [];
    internal readonly Dictionary<string, PFixedDropTable> PFixedDropTable = [];
    internal readonly Dictionary<string, PDropTableSystem> PDropTableSystem = [];
    internal readonly Dictionary<string, PDropTableMono> PDropTableMono = [];
    internal readonly Dictionary<string, PFunctionalNPCTable> PFunctionalNPCTable = [];
    internal readonly Dictionary<string, PFunctionalNPCTableMain> PFunctionalNPCTableMain = [];
    internal readonly Dictionary<string, PFunctionalNPCTableQD> PFunctionalNPCTableQD = [];
    internal readonly Dictionary<string, PFunctionalNPCCom> PFunctionalNPCCom = [];
    internal readonly Dictionary<string, PFunctionalNPCComQD> PFunctionalNPCComQD = [];
    internal readonly Dictionary<string, PPatrolMonsterClusterTable> PPatrolMonsterClusterTable = [];
    internal readonly Dictionary<string, CGachaRebateTable> CGachaRebateTable = [];
    internal readonly Dictionary<string, CGachaTable> CGachaTable = [];
    internal readonly Dictionary<string, PGemGlobalConfig> PGemGlobalConfig = [];
    internal readonly Dictionary<string, PGemTable> PGemTable = [];
    internal readonly Dictionary<string, PGraphicGuideTable> PGraphicGuideTable = [];
    internal readonly Dictionary<string, PHordeTable> PHordeTable = [];
    internal readonly Dictionary<string, CRepeatableDungeonsBattleTable> CRepeatableDungeonsBattleTable = [];
    internal readonly Dictionary<string, PHouseTable> PHouseTable = [];
    internal readonly Dictionary<string, CHouseTable> CHouseTable = [];
    internal readonly Dictionary<string, CHouseBlock> CHouseBlock = [];
    internal readonly Dictionary<string, CHouseZone> CHouseZone = [];
    internal readonly Dictionary<string, PHouseGradeTable> PHouseGradeTable = [];
    internal readonly Dictionary<string, PHouseCommTable> PHouseCommTable = [];
    internal readonly Dictionary<string, PHouseShopGoodsTable> PHouseShopGoodsTable = [];
    internal readonly Dictionary<string, PHouseShopMemberLevelTable> PHouseShopMemberLevelTable = [];
    internal readonly Dictionary<string, PHouseShopRefreshTable> PHouseShopRefreshTable = [];
    internal readonly Dictionary<string, PHouseGroupTable> PHouseGroupTable = [];
    internal readonly Dictionary<string, PHouseTargetTable> PHouseTargetTable = [];
    internal readonly Dictionary<string, PHouseDispatchTable> PHouseDispatchTable = [];
    internal readonly Dictionary<string, PHouseDispatchEffectTable> PHouseDispatchEffectTable = [];
    internal readonly Dictionary<string, PHouseFragment> PHouseFragment = [];
    internal readonly Dictionary<string, PHouseCharacterTable> PHouseCharacterTable = [];
    internal readonly Dictionary<string, PHouseGlobalEffectTable> PHouseGlobalEffectTable = [];
    internal readonly Dictionary<string, PIntelCenterConfig> PIntelCenterConfig = [];
    internal readonly Dictionary<string, PIntelLevel> PIntelLevel = [];
    internal readonly Dictionary<string, PHeadIconTable> PHeadIconTable = [];
    internal readonly Dictionary<string, PHeadFrameTable> PHeadFrameTable = [];
    internal readonly Dictionary<string, PTitleTable> PTitleTable = [];
    internal readonly Dictionary<string, PProfileDecorationTable> PProfileDecorationTable = [];
    internal readonly Dictionary<string, PProfileConstConfig> PProfileConstConfig = [];
    internal readonly Dictionary<string, PWhiteSpaceCodePointTable> PWhiteSpaceCodePointTable = [];
    internal readonly Dictionary<string, PDoubleWidthCodePointTable> PDoubleWidthCodePointTable = [];
    internal readonly Dictionary<string, PHouseLevelTable> PHouseLevelTable = [];
    internal readonly Dictionary<string, PInsideAttributeTable> PInsideAttributeTable = [];
    internal readonly Dictionary<string, PItemEffectTable> PItemEffectTable = [];
    internal readonly Dictionary<string, PItemEffectTypeTable> PItemEffectTypeTable = [];
    internal readonly Dictionary<string, PItemTable> PItemTable = [];
    internal readonly Dictionary<string, PBagTable> PBagTable = [];
    internal readonly Dictionary<string, PItemTypeTable> PItemTypeTable = [];
    internal readonly Dictionary<string, PLevelUpCostTable> PLevelUpCostTable = [];
    internal readonly Dictionary<string, PLevelUpExpTable> PLevelUpExpTable = [];
    internal readonly Dictionary<string, PLevelUpTemplateTable> PLevelUpTemplateTable = [];
    internal readonly Dictionary<string, PLimitGroupTable> PLimitGroupTable = [];
    internal readonly Dictionary<string, PMapDataTable> PMapDataTable = [];
    internal readonly Dictionary<string, PMoneyTable> PMoneyTable = [];
    internal readonly Dictionary<string, PMonthCardTable> PMonthCardTable = [];
    internal readonly Dictionary<string, PMotiveBreakLimitTable> PMotiveBreakLimitTable = [];
    internal readonly Dictionary<string, PMotiveRefineTemplateTable> PMotiveRefineTemplateTable = [];
    internal readonly Dictionary<string, PMotiveConstConfig> PMotiveConstConfig = [];
    internal readonly Dictionary<string, PMotiveSkinTable> PMotiveSkinTable = [];
    internal readonly Dictionary<string, PDecomposeMotiveTable> PDecomposeMotiveTable = [];
    internal readonly Dictionary<string, PDecomposeConstTable> PDecomposeConstTable = [];
    internal readonly Dictionary<string, PDecomposeItemTable> PDecomposeItemTable = [];
    internal readonly Dictionary<string, PExchangeTable> PExchangeTable = [];
    internal readonly Dictionary<string, PExchangeChargeTable> PExchangeChargeTable = [];
    internal readonly Dictionary<string, PMotiveBreakTemplateTable> PMotiveBreakTemplateTable = [];
    internal readonly Dictionary<string, PMotiveLevelCostTable> PMotiveLevelCostTable = [];
    internal readonly Dictionary<string, PMotiveLevelTemplateTable> PMotiveLevelTemplateTable = [];
    internal readonly Dictionary<string, PMotiveTable> PMotiveTable = [];
    internal readonly Dictionary<string, PNPCGroupEnterBattle> PNPCGroupEnterBattle = [];
    internal readonly Dictionary<string, POutsideAttributeTable> POutsideAttributeTable = [];
    internal readonly Dictionary<string, POutsideBuffTable> POutsideBuffTable = [];
    internal readonly Dictionary<string, PRefreshConfigTable> PRefreshConfigTable = [];
    internal readonly Dictionary<string, PRefreshTable> PRefreshTable = [];
    internal readonly Dictionary<string, PRegionProgressTable> PRegionProgressTable = [];
    internal readonly Dictionary<string, PRegionProgressTableDayfair> PRegionProgressTableDayfair = [];
    internal readonly Dictionary<string, PRegionProgressTableFour> PRegionProgressTableFour = [];
    internal readonly Dictionary<string, PRegionProgressTableMorgue> PRegionProgressTableMorgue = [];
    internal readonly Dictionary<string, PRegionProgressTypeRegistTable> PRegionProgressTypeRegistTable = [];
    internal readonly Dictionary<string, PRegionRewardDataTable> PRegionRewardDataTable = [];
    internal readonly Dictionary<string, PRegionRewardTable> PRegionRewardTable = [];
    internal readonly Dictionary<string, PRegionSequenceTable> PRegionSequenceTable = [];
    internal readonly Dictionary<string, PRegionSequenceTableDayfair> PRegionSequenceTableDayfair = [];
    internal readonly Dictionary<string, PRegionSequenceTableFour> PRegionSequenceTableFour = [];
    internal readonly Dictionary<string, PRegionSequenceTableMorgue> PRegionSequenceTableMorgue = [];
    internal readonly Dictionary<string, PRegionTable> PRegionTable = [];
    internal readonly Dictionary<string, PRepeatableDungeonsTable> PRepeatableDungeonsTable = [];
    internal readonly Dictionary<string, PSavePointTemplateTable> PSavePointTemplateTable = [];
    internal readonly Dictionary<string, PShopGoodsTable> PShopGoodsTable = [];
    internal readonly Dictionary<string, PStoreTableGift> PStoreTableGift = [];
    internal readonly Dictionary<string, PStoreTableItem> PStoreTableItem = [];
    internal readonly Dictionary<string, PShopBuffTable> PShopBuffTable = [];
    internal readonly Dictionary<string, PShopTable> PShopTable = [];
    internal readonly Dictionary<string, PShopGoodsPreconditionTable> PShopGoodsPreconditionTable = [];
    internal readonly Dictionary<string, PRegionalSecurityLevel> PRegionalSecurityLevel = [];
    internal readonly Dictionary<string, PSignInActivityRewardTable> PSignInActivityRewardTable = [];
    internal readonly Dictionary<string, PSilverCreatureCommon> PSilverCreatureCommon = [];
    internal readonly Dictionary<string, PSilverCreatureInstituteLevel> PSilverCreatureInstituteLevel = [];
    internal readonly Dictionary<string, PSilverCreatureGrowthTable> PSilverCreatureGrowthTable = [];
    internal readonly Dictionary<string, CSilverCreatureFightAttribute> CSilverCreatureFightAttribute = [];
    internal readonly Dictionary<string, PSkillGrowthCostTable> PSkillGrowthCostTable = [];
    internal readonly Dictionary<string, PSkillGrowthTable> PSkillGrowthTable = [];
    internal readonly Dictionary<string, PSubRegionNPCGroup> PSubRegionNPCGroup = [];
    internal readonly Dictionary<string, PLineMonsterLimitData> PLineMonsterLimitData = [];
    internal readonly Dictionary<string, PRegionMonsterLimitData> PRegionMonsterLimitData = [];
    internal readonly Dictionary<string, PSubRegionTable> PSubRegionTable = [];
    internal readonly Dictionary<string, PTalentTemplateTable> PTalentTemplateTable = [];
    internal readonly Dictionary<string, PTalentSkillContentTable> PTalentSkillContentTable = [];
    internal readonly Dictionary<string, PTalentAttributeContentTable> PTalentAttributeContentTable = [];
    internal readonly Dictionary<string, CBattleAttributeTable> CBattleAttributeTable = [];
    internal readonly Dictionary<string, PTalentNodeTable> PTalentNodeTable = [];
    internal readonly Dictionary<string, PTaskActionsDailyTask> PTaskActionsDailyTask = [];
    internal readonly Dictionary<string, PTaskActionsPOIQuest> PTaskActionsPOIQuest = [];
    internal readonly Dictionary<string, PTaskActionsQuestMain> PTaskActionsQuestMain = [];
    internal readonly Dictionary<string, PTaskActionsWanted> PTaskActionsWanted = [];
    internal readonly Dictionary<string, PTaskStepsDailyTask> PTaskStepsDailyTask = [];
    internal readonly Dictionary<string, PTaskStepsPOIQuest> PTaskStepsPOIQuest = [];
    internal readonly Dictionary<string, PTaskStepsQuestMain> PTaskStepsQuestMain = [];
    internal readonly Dictionary<string, PTaskStepsWanted> PTaskStepsWanted = [];
    internal readonly Dictionary<string, PTasksListDailyTask> PTasksListDailyTask = [];
    internal readonly Dictionary<string, PTasksListPOIQuest> PTasksListPOIQuest = [];
    internal readonly Dictionary<string, PTasksListQuestMain> PTasksListQuestMain = [];
    internal readonly Dictionary<string, PTasksListWanted> PTasksListWanted = [];
    internal readonly Dictionary<string, PTeamExpAwardTable> PTeamExpAwardTable = [];
    internal readonly Dictionary<string, PTeamLevelTable> PTeamLevelTable = [];
    internal readonly Dictionary<string, PTeleportPointTemplateTable> PTeleportPointTemplateTable = [];
    internal readonly Dictionary<string, PTemplateMailTable> PTemplateMailTable = [];
    internal readonly Dictionary<string, PTmpCharacterTable> PTmpCharacterTable = [];
    internal readonly Dictionary<string, PTmpTeamTable> PTmpTeamTable = [];
    internal readonly Dictionary<string, PTmpTrainingGroupTable> PTmpTrainingGroupTable = [];
    internal readonly Dictionary<string, PTmpTalentTable> PTmpTalentTable = [];
    internal readonly Dictionary<string, PTmpMotiveTable> PTmpMotiveTable = [];
    internal readonly Dictionary<string, PTmpMainEquipmentTable> PTmpMainEquipmentTable = [];
    internal readonly Dictionary<string, PTmpSubEquipmentTable> PTmpSubEquipmentTable = [];
    internal readonly Dictionary<string, PMainEquipmentTable> PMainEquipmentTable = [];
    internal readonly Dictionary<string, PSubEquipmentTable> PSubEquipmentTable = [];
    internal readonly Dictionary<string, PSubEquipmentAttrGroupTable> PSubEquipmentAttrGroupTable = [];
    internal readonly Dictionary<string, PMainEquipmentRefineTable> PMainEquipmentRefineTable = [];
    internal readonly Dictionary<string, PSubEquipmentAttrScaleTable> PSubEquipmentAttrScaleTable = [];
    internal readonly Dictionary<string, PMainEquipmentEnchantTable> PMainEquipmentEnchantTable = [];
    internal readonly Dictionary<string, PMainEquipmentEnchantLvTable> PMainEquipmentEnchantLvTable = [];
    internal readonly Dictionary<string, PMainEquipmentEnchantPoolTable> PMainEquipmentEnchantPoolTable = [];
    internal readonly Dictionary<string, PMainEquipmentEnchantRandTable> PMainEquipmentEnchantRandTable = [];
    internal readonly Dictionary<string, PSubEquipmentSuitTable> PSubEquipmentSuitTable = [];
    internal readonly Dictionary<string, PEquipmentConstConfig> PEquipmentConstConfig = [];
    internal readonly Dictionary<string, PConstellationTable> PConstellationTable = [];
    internal readonly Dictionary<string, PMapTeamTable> PMapTeamTable = [];
    internal readonly Dictionary<string, PUnlockConditionTable> PUnlockConditionTable = [];
    internal readonly Dictionary<string, PGlobalEventFinishUnlock> PGlobalEventFinishUnlock = [];
    internal readonly Dictionary<string, PGlobalEventFinishNewbie> PGlobalEventFinishNewbie = [];
    internal readonly Dictionary<string, PGlobalEventFinishDailyMisson> PGlobalEventFinishDailyMisson = [];
    internal readonly Dictionary<string, PGlobalEventFinishAchievement> PGlobalEventFinishAchievement = [];
    internal readonly Dictionary<string, PGlobalEventTable> PGlobalEventTable = [];
    internal readonly Dictionary<string, PGuidePlatformTable> PGuidePlatformTable = [];
    internal readonly Dictionary<string, CGuideStepTable> CGuideStepTable = [];
    internal readonly Dictionary<string, PUnlockFeatureTable> PUnlockFeatureTable = [];
    internal readonly Dictionary<string, PWPAdvContentTable> PWPAdvContentTable = [];
    internal readonly Dictionary<string, PWPAdvDialogTable> PWPAdvDialogTable = [];
    internal readonly Dictionary<string, PWPAdvOptionTable> PWPAdvOptionTable = [];
    internal readonly Dictionary<string, PWPAdventureTable> PWPAdventureTable = [];
    internal readonly Dictionary<string, PWPAwardGroup> PWPAwardGroup = [];
    internal readonly Dictionary<string, PWPShop> PWPShop = [];
    internal readonly Dictionary<string, PWPSwitch> PWPSwitch = [];
    internal readonly Dictionary<string, PWPZombieContent> PWPZombieContent = [];
    internal readonly Dictionary<string, PWPTalentTable> PWPTalentTable = [];
    internal readonly Dictionary<string, PWPTalentNodeTable> PWPTalentNodeTable = [];
    internal readonly Dictionary<string, PWPCreditTable> PWPCreditTable = [];
    internal readonly Dictionary<string, PWPCreditAwardTable> PWPCreditAwardTable = [];
    internal readonly Dictionary<string, SWantedPosterAwardTable> SWantedPosterAwardTable = [];
    internal readonly Dictionary<string, PWantedPosterBlessBondTable> PWantedPosterBlessBondTable = [];
    internal readonly Dictionary<string, PWantedPosterBlessTable> PWantedPosterBlessTable = [];
    internal readonly Dictionary<string, PWantedPosterConfig> PWantedPosterConfig = [];
    internal readonly Dictionary<string, PWantedPosterCreatureTable> PWantedPosterCreatureTable = [];
    internal readonly Dictionary<string, PWantedPosterEffect> PWantedPosterEffect = [];
    internal readonly Dictionary<string, PWantedPosterEntryTable> PWantedPosterEntryTable = [];
    internal readonly Dictionary<string, PWantedPosterEventTable> PWantedPosterEventTable = [];
    internal readonly Dictionary<string, PWPRoomTable> PWPRoomTable = [];
    internal readonly Dictionary<string, PWantedPosterNPC> PWantedPosterNPC = [];
    internal readonly Dictionary<string, PWantedPosterProcessTable> PWantedPosterProcessTable = [];
    internal readonly Dictionary<string, PWantedPosterRelicTable> PWantedPosterRelicTable = [];
    internal readonly Dictionary<string, PWantedPosterRevive> PWantedPosterRevive = [];
    internal readonly Dictionary<string, PWantedPosterShop> PWantedPosterShop = [];
    internal readonly Dictionary<string, PWantedPosterStepCountTable> PWantedPosterStepCountTable = [];
    internal readonly Dictionary<string, PWantedPosterTable> PWantedPosterTable = [];
    internal readonly Dictionary<string, PWorldCollectObjTable> PWorldCollectObjTable = [];
    internal readonly Dictionary<string, PTaskPersistentTableQuestMain> PTaskPersistentTableQuestMain = [];
    internal readonly Dictionary<string, PTaskPersistentTablePOIQuest> PTaskPersistentTablePOIQuest = [];
    internal readonly Dictionary<string, PWorldLevelTable> PWorldLevelTable = [];
    internal readonly Dictionary<string, SDropTable> SDropTable = [];
    internal readonly Dictionary<string, SPlayerIniTable> SPlayerIniTable = [];
    internal readonly Dictionary<string, SServerGlobalConfig> SServerGlobalConfig = [];

    public CharacterAssets Characters { get; private set; } = null!;
    public CharacterSkinAssets CharacterSkins { get; private set; } = null!;
    public HorseRaceAssets HorseRacing { get; private set; } = null!;
    public AffinityAssets Affinity { get; private set; } = null!;
    public MemoryAssets Memories { get; private set; } = null!;
    public AttribAssets Attribs { get; private set; } = null!;
    public InsideAttributeAssets Inside { get; private set; } = null!;
    public GlobalConfigAssets GlobalConfig { get; private set; } = null!;
    public RoleNamingAssets RoleNaming { get; private set; } = null!;
    public WantedBattleAwardAssets WantedBattleAwards { get; private set; } = null!;
    public WantedCreatureAssets WantedCreatures { get; private set; } = null!;
    public WantedEventPoolAssets WantedEventPools { get; private set; } = null!;
    public WantedGemAssets WantedGems { get; private set; } = null!;
    public WantedShopAssets WantedShops { get; private set; } = null!;
    public WantedProgressAssets WantedProgress { get; private set; } = null!;
    public WantedModifierAssets WantedModifiers { get; private set; } = null!;
    public InventoryAssets Inventory { get; private set; } = null!;
    public RookieGuideAssets RookieGuides { get; private set; } = null!;
    public ProgressionAssets Progression { get; private set; } = null!;
    public TeamExpAssets TeamExpAwards { get; private set; } = null!;
    public ItemAssets Items { get; private set; } = null!;
    public ItemEconomyAssets ItemEconomy { get; private set; } = null!;
    public PlayerLevelRewardAssets PlayerLevelRewards { get; private set; } = null!;
    public ItemEffectAssets ItemEffects { get; private set; } = null!;
    public MapAssets Maps { get; private set; } = null!;
    public SkillAssets Skills { get; private set; } = null!;
    public TalentAssets Talents { get; private set; } = null!;
    public GuideAssets Guides { get; private set; } = null!;
    public DropAssets Drops { get; private set; } = null!;
    public MailAssets Mail { get; private set; } = null!;
    public LimitAssets Limits { get; private set; } = null!;
    public StaminaExchangeAssets StaminaExchanges { get; private set; } = null!;
    public ShopAssets Shops { get; private set; } = null!;
    public StoreAssets Store { get; private set; } = null!;
    public MotiveAssets Motives { get; private set; } = null!;
    public GachaAssets Gacha { get; private set; } = null!;
    public NoticeAssets Notices { get; private set; } = null!;
    public RedeemCodeAssets RedeemCodes { get; private set; } = null!;
    public SystemMailAssets SystemMails { get; private set; } = null!;
    public CollectionAssets Collections { get; private set; } = null!;
    public GemAssets Gems { get; private set; } = null!;
    public ExposeAssets Expose { get; private set; } = null!;
    public CraftingAssets Crafting { get; private set; } = null!;
    public WindRoadAssets WindRoads { get; private set; } = null!;
    public InteractionAssets Interactions { get; private set; } = null!;
    public WorldSkillAssets WorldSkills { get; private set; } = null!;
    public LockPickingAssets LockPicking { get; private set; } = null!;
    public WantedSelectionAssets WantedSelections { get; private set; } = null!;
    public ClientRecordAssets ClientRecords { get; private set; } = null!;
    public FollowRewardAssets FollowRewards { get; private set; } = null!;
    public SignGiftAssets SignGifts { get; private set; } = null!;
    public NewspaperAssets Newspapers { get; private set; } = null!;
    public FurnitureAssets Furniture { get; private set; } = null!;
    public InteriorTaskAssets InteriorTasks { get; private set; } = null!;
    public NewbieAssets Newbies { get; private set; } = null!;
    public TaskActivityAssets TaskActivities { get; private set; } = null!;
    public BlindBoxAssets BlindBoxes { get; private set; } = null!;
    public CoffeeAssets Coffee { get; private set; } = null!;
    public BalatroAssets Balatro { get; private set; } = null!;
    public AbyssAssets Abyss { get; private set; } = null!;
    public ChatAssets Chat { get; private set; } = null!;
    public BattleDataAssets BattleData { get; private set; } = null!;
    public PatrolAssets Patrols { get; private set; } = null!;
    public BlackboardAssets Blackboards { get; private set; } = null!;
    public FriendAssets Friends { get; private set; } = null!;
    public ChallengeStageAssets ChallengeStages { get; private set; } = null!;
    public MultiRewardAssets MultiRewards { get; private set; } = null!;
    public BigMonthCardAssets BigMonthCards { get; private set; } = null!;
    public MonthlyPurchaseRewardAssets MonthlyPurchaseRewards { get; private set; } = null!;
    public HuntAssets Hunts { get; private set; } = null!;
    public TaskAssets Tasks { get; private set; } = null!;
    public GameTimeAssets GameTime { get; private set; } = null!;
    public CaseAssets Cases { get; private set; } = null!;
    public AchievementAssets Achievements { get; private set; } = null!;
    public UnlockAssets Unlocks { get; private set; } = null!;
    public BattlePassAssets BattlePasses { get; private set; } = null!;
    public HouseAssets Houses { get; private set; } = null!;
    public HouseDispatchAssets HouseDispatch { get; private set; } = null!;
    public ProfileAssets Profiles { get; private set; } = null!;
    public SettingAssets Settings { get; private set; } = null!;
    public WorldAssets Worlds { get; private set; } = null!;
    public TaskAcceptanceAssets TaskAcceptance { get; private set; } = null!;
    public DailyMissionAssets DailyMissions { get; private set; } = null!;
    public SignInAssets SignIn { get; private set; } = null!;
    public ActivityAssets Activities { get; private set; } = null!;
    public RegionProgressAssets RegionProgress { get; private set; } = null!;
    public SilverCreatureAssets SilverCreatures { get; private set; } = null!;
    public TmpTeamAssets TmpTeams { get; private set; } = null!;
    public TrialLoadoutAssets TrialLoadouts { get; private set; } = null!;
    public EquipmentAssets Equipment { get; private set; } = null!;
    public ConstellationAssets Constellations { get; private set; } = null!;
    public ChargeAssets Charge { get; private set; } = null!;
    public DropTableAssets DropTable { get; private set; } = null!;
    public BattleRewardAssets BattleRewards { get; private set; } = null!;
    public DungeonAssets Dungeons { get; private set; } = null!;
    public DungeonRewardAssets DungeonRewards { get; private set; } = null!;
    public WantedAssets Wanted { get; private set; } = null!;
    public StarterAssets Starter { get; private set; } = null!;
    public GameplayPolicy Policy { get; private set; } = null!;
    public FunctionDisableAssets FunctionDisable { get; private set; } = null!;
    public VehicleAssets Vehicles { get; private set; } = null!;
    public ButlerAssets Butlers { get; private set; } = null!;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (logger is not null)
            foreach (var warning in ContentValidator.Validate(assetsDir))
                logger.LogWarning("Content: {Warning}", warning);
        Resources.Initialize(Path.Combine(assetsDir, "tables"));
        TableLoader.Initialize(this);
        Policy = GameplayPolicy.Load(Path.Combine(assetsDir, "gameplay-policy.json"));
        FunctionDisable = new FunctionDisableAssets(CSystemIDTable.Values, Policy.DisabledSystems);
        WantedEventPools = new WantedEventPoolAssets(SWantedPosterEventPoolTable.Values);
        WantedGems = new WantedGemAssets(PWPGem.Values, PWPGemPool.Values, PWPGemRecommend.Values);

        Inside = new InsideAttributeAssets(PInsideAttributeTable, CBattleAttributeTable);

        Characters = new CharacterAssets(
            PCharacterTable, PCharacterSkillGroupTable, PSkillGrowthTable, PBreakTemplateTable,
            PLevelUpTemplateTable, PBreakLimitTable, PLevelUpCostTable, PTalentSkillContentTable.Values);
        var columns = new AttributeColumns(Inside, POutsideAttributeTable);
        WantedCreatures = new WantedCreatureAssets(PWPCreatureLevelTable.Values, PWPCreatureFightAttrTable.Values, columns);
        Attribs = new AttribAssets(PDevelopAttributeTable, CFixedAttributeTable, POutsideAttributeTable, Inside, columns);

        if (!COutsideAttributeSourceTable.Values.Select(row => row.Id).Order().SequenceEqual(Enum.GetValues<OutsideAttributeSource>()))
            throw new ResourceException("C_OutsideAttributeSourceTable", "Attribute source IDs differ from the native source enum");

        GlobalConfig = new GlobalConfigAssets(SServerGlobalConfig);
        RoleNaming = new RoleNamingAssets(CCreateRoleConfig.Values, PValidCodePointTable.Values, PNumberCodePointTable.Values);
        Progression = new ProgressionAssets(PLevelUpExpTable, PTeamLevelTable, PWorldLevelTable);
        TeamExpAwards = new TeamExpAssets(PTeamExpAwardTable);
        Items = new ItemAssets(PItemTable, PItemTypeTable, PMoneyTable, PCharacterConstConfig);
        CharacterSkins = new CharacterSkinAssets(this);
        ItemEconomy = new ItemEconomyAssets(this);
        Inventory = new InventoryAssets(PBagTable, PItemTypeTable, PItemTable);
        Vehicles = new VehicleAssets(this);
        Butlers = new ButlerAssets(this, columns, Path.Combine(assetsDir, "butler-rewards.json"));
        ItemEffects = new ItemEffectAssets(PItemTable, PItemEffectTable, PItemEffectTypeTable, POutsideBuffTable, columns);

        if (logger is not null)
            foreach (var missing in ItemEffects.MissingEffects)
                logger.LogWarning("Item {ItemId} is unavailable: native item effect {EffectId} is missing", missing.ItemId, missing.EffectId);
        // DataTableFallback.Composites gives Main precedence over Com, QD, and Com_QD; keep base-only rows as fallback.
        var functionalNpcs = PFunctionalNPCTable.Values
            .Concat(PFunctionalNPCComQD.Values)
            .Concat(PFunctionalNPCTableQD.Values)
            .Concat(PFunctionalNPCCom.Values)
            .Concat(PFunctionalNPCTableMain.Values);
        Maps = new MapAssets(PMapDataTable, functionalNpcs, PSavePointTemplateTable, PTeleportPointTemplateTable);
        Patrols = new PatrolAssets(PPatrolMonsterClusterTable.Values, PRefreshTable.Values);
        if (logger is not null)
            foreach (var npcId in Maps.MissingNpcPositions)
                logger.LogWarning("NPC {NpcId} has no complete placement; position requests will omit it", npcId);

        Expose = new ExposeAssets(
            PSubRegionNPCGroup, PNPCGroupEnterBattle, CNPCGroupTable,
            PLineMonsterLimitData, PRegionMonsterLimitData, CWorldData, PSubRegionTable);

        if (logger is not null)
            foreach (var missing in Expose.MissingGroups)
                logger.LogWarning("Ignoring exposure entry in subregion {SubregionId}: NPC group {NpcGroupId} has no native definition",
                    missing.SubregionId, missing.NpcGroupId);
        Skills = new SkillAssets(PSkillGrowthTable, PSkillGrowthCostTable, Items, Policy.SkillCostItemOverrides);

        Talents = new TalentAssets(PTalentTemplateTable, PTalentNodeTable,
            PTalentSkillContentTable, PTalentAttributeContentTable, PSkillGrowthTable, Inside);
        Guides = new GuideAssets(PGraphicGuideTable);

        Drops = new DropAssets(PFixedDropTable, PDropTableMono);
        DropTable = new DropTableAssets(SDropTable, PDropTableSystem.Values, Items);
        Affinity = new AffinityAssets(this);
        Memories = new MemoryAssets(this);
        Crafting = new CraftingAssets(this);
        WindRoads = new WindRoadAssets(this);
        Interactions = new InteractionAssets(this);
        WorldSkills = new WorldSkillAssets(this);
        LockPicking = new LockPickingAssets(this);
        WantedSelections = new WantedSelectionAssets(this);
        ClientRecords = new ClientRecordAssets(this);
        FollowRewards = new FollowRewardAssets(this);
        Newspapers = new NewspaperAssets(this);
        Furniture = new FurnitureAssets(this);
        BlindBoxes = new BlindBoxAssets(this);
        Coffee = new CoffeeAssets(this);
        Balatro = new BalatroAssets(this);
        Abyss = new AbyssAssets(this);
        Chat = new ChatAssets(this);
        BattleData = new BattleDataAssets(Path.Combine(assetsDir, "battle-data"));
        Blackboards = new BlackboardAssets(this);

        if (BattleData.Count == 0 && !BattleData.HasDefaultProfile)
            logger?.LogWarning("No serialized P_SyncBattleDataSystem rows are installed; battle-data queries will report missing AttributeIDs");
        if (BattleData.HasDefaultProfile)
            logger?.LogInformation("Server-authored battle attribute profile enabled for rows without an installed payload");
        Friends = new FriendAssets(this);
        MultiRewards = new MultiRewardAssets(this);
        BigMonthCards = new BigMonthCardAssets(this);
        MonthlyPurchaseRewards = new MonthlyPurchaseRewardAssets(this);
        BattleRewards = new BattleRewardAssets(PBattleFieldRewardTable, PBattleFieldRewardGroupTable);
        Limits = new LimitAssets(PLimitGroupTable, PRefreshConfigTable, PCollectionRewardLimitTable, Policy.LimitRefreshSchedules);
        StaminaExchanges = new StaminaExchangeAssets(this);
        Mail = new MailAssets(PTemplateMailTable);
        Shops = new ShopAssets(PShopTable, PShopGoodsTable, PShopBuffTable, PShopGoodsPreconditionTable);

        Motives = new MotiveAssets(this);

        Gacha = new GachaAssets(
            CGachaTable, CGachaRebateTable, Items,
            Path.Combine(assetsDir, "banners.json"));
        Notices = new NoticeAssets(Path.Combine(assetsDir, "notices.json"));
        RedeemCodes = new RedeemCodeAssets(Path.Combine(assetsDir, "redeem-codes.json"), Items);
        SystemMails = new SystemMailAssets(Path.Combine(assetsDir, "system-mails.json"), Items);

        Collections = new CollectionAssets(PCollectionTable, PCollectionDropTable, PWorldCollectObjTable,
            PTaskPersistentTableQuestMain.Values.Concat<PTaskPersistentTable>(PTaskPersistentTablePOIQuest.Values), PDropTableSystem.Values,
            Items, Limits, DropTable);
        Gems = new GemAssets(PGemTable, PGemGlobalConfig);

        GameTime = new GameTimeAssets(PGameTimeTable);

        Tasks = new TaskAssets(
            PTasksListQuestMain, PTaskStepsQuestMain, PTaskActionsQuestMain, CTaskTaskUITable,
            PTasksListPOIQuest, PTaskStepsPOIQuest, PTaskActionsPOIQuest, CTaskTaskUITablePOI,
            PTasksListWanted, PTaskStepsWanted, PTaskActionsWanted,
            PTasksListDailyTask, PTaskStepsDailyTask, PTaskActionsDailyTask,
            Items);

        Tasks.LoadVariables(PTaskLocalVarQuestMain.Values.Cast<PTaskLocalVariable>()
            .Concat(PTaskLocalVarPOIQuest.Values).Concat(PTaskLocalVarWanted.Values).Concat(PTaskLocalVarDailyTask.Values));
        Hunts = new HuntAssets(this);
        PlayerLevelRewards = new PlayerLevelRewardAssets(this);
        InteriorTasks = new InteriorTaskAssets(this);
        Newbies = new NewbieAssets(this);
        Activities = new ActivityAssets(PNewActivityTable, Items, Policy.TaskActivityStarts);
        TaskActivities = new TaskActivityAssets(this);
        ChallengeStages = new ChallengeStageAssets(this);
        DailyMissions = new DailyMissionAssets(PDailyMissionTable, PDailyMissionRewardTable, Items);
        Cases = new CaseAssets(this);

        if (Cases.UnsupportedAdvanceStages.Count > 0)
            logger?.LogWarning("Case stages use advancement types absent from the client enum: {StageIds}",
                string.Join(", ", Cases.UnsupportedAdvanceStages));
        Achievements = new AchievementAssets(PAchievementTable, PAchievementGroupTable, PAchievementCategoryTable, Items);

        Unlocks = new UnlockAssets(PUnlockConditionTable, PUnlockFeatureTable, CSystemIDTable,
            PGlobalEventFinishUnlock.Values.Cast<GlobalEventFinishRow>()
                .Concat(PGlobalEventFinishNewbie.Values).Concat(PGlobalEventFinishDailyMisson.Values)
                .Concat(PGlobalEventFinishAchievement.Values), PGlobalEventTable.Values,
            Achievements.Requirements.Concat(DailyMissions.Requirements).Concat(Butlers.Requirements).Concat(BigMonthCards.Requirements)
                .Concat(InteriorTasks.Requirements).Concat(Newbies.Requirements).Concat(TaskActivities.Requirements));
        RookieGuides = new RookieGuideAssets(PGuidePlatformTable.Values, CGuideStepTable.Values);
        BattlePasses = new BattlePassAssets(PBattlePass, PBattlePassLevel, Items);
        Houses = new HouseAssets(this);
        HouseDispatch = new HouseDispatchAssets(this);
        Profiles = new ProfileAssets(this);
        Settings = new SettingAssets(this);
        Worlds = new WorldAssets(CWorldData, PMapDataTable.Values);
        TaskAcceptance = new TaskAcceptanceAssets(this);

        SignIn = new SignInAssets(Activities, PSignInActivityRewardTable, Items);

        RegionProgress = new RegionProgressAssets(
            PRegionProgressTable, PRegionRewardTable, PRegionRewardDataTable, PRegionSequenceTable,
            PSubRegionTable, PRegionTable, PRegionProgressTypeRegistTable, CSubRegionConfigReadTarget,
            PRegionProgressTableMorgue, PRegionProgressTableFour, PRegionProgressTableDayfair,
            PRegionSequenceTableMorgue, PRegionSequenceTableFour, PRegionSequenceTableDayfair,
            PCollectionSubRegionMapping, Items, PRegionalSecurityLevel.Values);
        SilverCreatures = new SilverCreatureAssets(this, columns);

        if (SilverCreatures.MissingGrowthItems.Count > 0)
            logger?.LogWarning("Silver creature items reference missing growth rows: {ItemIds}",
                string.Join(", ", SilverCreatures.MissingGrowthItems));

        TmpTeams = new TmpTeamAssets(PTmpTeamTable, PTmpCharacterTable, PTmpTrainingGroupTable,
            PMapTeamTable, Maps, PCharacterConstConfig,
            PTaskPersistentTableQuestMain.Values.Concat<PTaskPersistentTable>(PTaskPersistentTablePOIQuest.Values));
        Constellations = new ConstellationAssets(PConstellationTable, PCharacterTable, Inside);
        Equipment = new EquipmentAssets(this);
        TrialLoadouts = new TrialLoadoutAssets(this);
        SignGifts = new SignGiftAssets(PCumulativeSignGiftTable, PCumulativeSignGiftRewardTable, Items);
        Store = new StoreAssets(PStoreTableGift.Values.Concat<PStoreTable>(PStoreTableItem.Values), Items);
        Charge = new ChargeAssets(PChargeTable, PNewChargeMoneyTable, PMonthCardTable, Items, Policy.BigMonthCardBindDiamondPrices,
            SignGifts, Policy.SignGiftBindDiamondPrices, Store, Policy.StoreGiftBindDiamondPrices, Policy.ChargeCheckout);
        DungeonRewards = new DungeonRewardAssets(PDropTableSystem.Values, SDungeonDropTable, Items,
            new ImplementDropAssets(PDropTableSystem.Values, SImplementDropTable.Values, PSubEquipmentTable.Values, Items));

        Dungeons = new DungeonAssets(PRepeatableDungeonsTable, PDungeonsTypeTable, PHordeTable,
            CRepeatableDungeonsBattleTable, PRepeatableDungeonsGroupTable, DungeonRewards);
        HorseRacing = new HorseRaceAssets(this);

        Wanted = new WantedAssets(
            PWantedPosterTable, PWantedPosterEntryTable, PWantedPosterProcessTable, PWantedPosterEventTable, PWPRoomTable,
            PWantedPosterStepCountTable, PWantedPosterNPC, PWantedPosterBlessTable, PWantedPosterBlessBondTable,
            PWantedPosterRelicTable, PWantedPosterCreatureTable, PWantedPosterShop,
            PWantedPosterRevive,
            PWPAdventureTable, PWPAdvContentTable, PWPAdvDialogTable, PWPAdvOptionTable,
            PWantedPosterConfig, PWantedPosterEffect, SWantedPosterAwardTable, PDropTableSystem, Items);
        foreach (var (effect, award) in Policy.Wanted.AdventureEffectAwards)
            if (Wanted.Award(award) is null || !PWPAdvOptionTable.Values.Any(option => option.OptionEffect.Contains(effect)))
                throw new ResourceException("gameplay-policy.json", $"Invalid Wanted adventure effect {effect} or award {award}.");

        WantedBattleAwards = new WantedBattleAwardAssets(PWPAwardGroup.Values, PWPZombieContent.Values, PWantedPosterNPC.Values, Wanted);
        WantedShops = new WantedShopAssets(PWPShop.Values, Wanted, WantedGems, PWPSwitch.Values);

        WantedProgress = new WantedProgressAssets(PWPTalentTable.Values, PWPTalentNodeTable.Values,
            PWPCreditTable.Values, PWPCreditAwardTable.Values, Items);
        WantedModifiers = new WantedModifierAssets(POutsideBuffTable.Values, columns);

        Starter = new StarterAssets(SPlayerIniTable, Maps, Items, Characters, GlobalConfig, Tasks, PCharacterConstConfig);

        return Task.CompletedTask;
    }

    internal IReadOnlyList<ItemGrant> FixedSystemRewards(uint id)
    {
        var row = PDropTableSystem.Values.SingleOrDefault(row => row.Id == id);

        if (row is null || row.SubDrops.Count != 0 || row.DropGroupId.Count != 0)
            throw new ResourceException("P_DropTable_System.json", $"Drop {id} is missing or requires unresolved random groups");

        var rewards = RewardStrings.Parse(id, row.FixedDrop).Select(item => Items.Exists(item.ItemId) ?
            item :
            item with {
                ItemId = Items.CurrencyItemFor(checked((int)item.ItemId))
                         ?? throw new ResourceException("P_DropTable_System.json", $"Unknown item or currency alias {item.ItemId}")
            }).ToArray();

        if (rewards.Length == 0)
            throw new ResourceException("P_DropTable_System.json", $"Drop {id} has no usable fixed rewards");

        return rewards;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
