using System.Text.Json.Serialization;
using Lunaria.Game.Collections;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Lunaria.Game.Player.Managers;

namespace Lunaria.Game.Player.Persistence.Saves;

/// <summary>Saved timestamps use Unix seconds except achievement finish times, which use milliseconds. GameTimeMinutes uses minutes.</summary>
public sealed record RoleSaveDocument
{
    public ProfileState? Profile { get; init; }
    public SettingState? Settings { get; init; }
    public CharacterGuideBookState? CharacterGuideBook { get; init; }
    public VehicleState? Vehicles { get; init; }
    public IReadOnlyList<ButlerSkillState> ButlerSkills { get; init; } = [];
    public ButlerProductionState ButlerProduction { get; init; } = new();
    public AffinitySave Affinity { get; init; } = new();
    public MemorySave Memories { get; init; } = new();
    public ExposeSave Expose { get; init; } = new();
    public CraftingSave Crafting { get; init; } = new();
    public WindRoadSave WindRoads { get; init; } = new();
    public InteractionSave Interactions { get; init; } = new();
    public WorldSkillSave WorldSkills { get; init; } = new();
    public LockPickingSave LockPicking { get; init; } = new();
    public IReadOnlyList<uint> FavoriteGameplayIds { get; init; } = [];
    public IReadOnlyList<uint> RevealedTextMaskIds { get; init; } = [];
    public FollowRewardSave FollowRewards { get; init; } = new();
    public SignGiftSave SignGifts { get; init; } = new();
    public NewspaperSave Newspapers { get; init; } = new();
    public FurnitureSave Furniture { get; init; } = new();
    public BlindBoxSave BlindBoxes { get; init; } = new();
    public CoffeeSave Coffee { get; init; } = new();
    public BalatroSave Balatro { get; init; } = new();
    public AbyssSave Abyss { get; init; } = new();
    public BattleDataSave BattleData { get; init; } = new();
    public BlackboardSave Blackboards { get; init; } = new();
    public FriendDiscoverySave FriendDiscovery { get; init; } = new();
    public ChallengeStageSave ChallengeStages { get; init; } = new();
    public MultiRewardSave MultiRewards { get; init; } = new();
    public BigMonthCardSave BigMonthCards { get; init; } = new();
    public HuntSave Hunts { get; init; } = new();
    public PlayerLevelRewardSave PlayerLevelRewards { get; init; } = new();
    public InteriorTaskSave InteriorTasks { get; init; } = new();
    public NewbieSave Newbies { get; init; } = new();
    public TaskActivitySave TaskActivities { get; init; } = new();
    public IntelRiskState IntelRisk { get; init; } = new();
    public IReadOnlyList<HorseTrackState> HorseRacing { get; init; } = [];
    // Missing in pre-versioned saves. Only capture/migration sets the current version.
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; init; }

    [JsonPropertyName("motive_appearance")]
    public Lunaria.Game.Motives.MotiveAppearance? MotiveAppearance { get; init; }

    [JsonPropertyName("equipment")]
    public IReadOnlyList<Lunaria.Game.Equipment.EquipmentState> Equipment { get; init; } = [];

    [JsonPropertyName("pending_reward_mail")]
    public IReadOnlyList<IReadOnlyList<ItemGrant>> PendingRewardMail { get; init; } = [];

    [JsonPropertyName("completed_surveys")]
    public IReadOnlyList<uint> CompletedSurveys { get; init; } = [];

    [JsonPropertyName("redeemed_codes")]
    public IReadOnlyList<string> RedeemedCodes { get; init; } = [];

    [JsonPropertyName("received_system_mails")]
    public IReadOnlyList<string> ReceivedSystemMails { get; init; } = [];

    [JsonPropertyName("rookie_guides")]
    public Lunaria.Game.Guide.RookieGuideSave? RookieGuides { get; init; }

    [JsonPropertyName("global_events")]
    public Lunaria.Game.Progression.GlobalEventSave? GlobalEvents { get; init; }

    [JsonPropertyName("activity_unlocks")]
    public IReadOnlyList<uint> ActivityUnlocks { get; init; } = [];

    [JsonPropertyName("progress")]
    public ProgressSave? Progress { get; init; }

    [JsonPropertyName("character_vitals")]
    public IReadOnlyList<CharacterVitalSave> CharacterVitals { get; init; } = [];

    [JsonPropertyName(RoleSaveMapper.CharacterSkinSection)]
    public Lunaria.Game.Characters.CharacterSkinSave? CharacterSkins { get; init; }

    [JsonPropertyName("map")]
    public MapSave? Map { get; init; }

    [JsonPropertyName("teams")]
    public IReadOnlyList<TeamSave> Teams { get; init; } = [];

    [JsonPropertyName("current_team")]
    public uint CurrentTeam { get; init; }

    [JsonPropertyName("using_member_slot")]
    public uint UsingMemberSlot { get; init; }

    [JsonPropertyName("skill_groups")]
    public IReadOnlyList<SkillGroupSave> SkillGroups { get; init; } = [];

    [JsonPropertyName("talents")]
    public IReadOnlyList<TalentSave> Talents { get; init; } = [];

    [JsonPropertyName("constellations")]
    public IReadOnlyDictionary<ulong, uint> Constellations { get; init; } = new Dictionary<ulong, uint>();

    [JsonPropertyName("bag")]
    public IReadOnlyList<ItemSave> Bag { get; init; } = [];

    [JsonPropertyName("obtained_items")]
    public IReadOnlyList<uint> ObtainedItems { get; init; } = [];

    [JsonPropertyName("item_cds")]
    public IReadOnlyList<ItemCdSave> ItemCds { get; init; } = [];

    [JsonPropertyName("wallet")]
    public IReadOnlyList<MoneySave> Wallet { get; init; } = [];

    [JsonPropertyName("limits")]
    public IReadOnlyList<LimitSave> Limits { get; init; } = [];

    [JsonPropertyName("shop")]
    public IReadOnlyList<ShopSave> Shop { get; init; } = [];

    [JsonPropertyName("store")]
    public IReadOnlyList<ShopSave> Store { get; init; } = [];

    [JsonPropertyName("gacha")]
    public Lunaria.Game.Gacha.GachaSave? Gacha { get; init; }

    [JsonPropertyName("collections")]
    public IReadOnlyList<CollectionSave> Collections { get; init; } = [];

    [JsonPropertyName("battle_chests")]
    public IReadOnlyList<CollectionState> BattleChests { get; init; } = [];

    public IReadOnlyList<uint> GatheredCollections { get; init; } = [];
    public IReadOnlyList<ulong> CollectedInstances { get; init; } = [];

    public uint GameTimeMinutes { get; init; }
    public uint? CurrentWeather { get; init; }

    [JsonPropertyName("quests")]
    public QuestsSave? Quests { get; init; }

    [JsonPropertyName("cases")]
    public CaseSave? Cases { get; init; }

    [JsonPropertyName("achievements")]
    public AchievementSave? Achievements { get; init; }

    [JsonPropertyName("houses")]
    public HouseSave? Houses { get; init; }

    [JsonPropertyName("daily_missions")]
    public DailyMissionSave? DailyMissions { get; init; }

    [JsonPropertyName("signin")]
    public SignInSave? SignIn { get; init; }

    [JsonPropertyName("battle_passes")]
    public BattlePassSave? BattlePasses { get; init; }

    [JsonPropertyName("region_progress")]
    public RegionProgressSave? RegionProgress { get; init; }

    [JsonPropertyName("silver_creatures")]
    public SilverCreatureSave? SilverCreatures { get; init; }

    [JsonPropertyName("buffs")]
    public IReadOnlyList<BuffSave> Buffs { get; init; } = [];

    public IReadOnlyList<TemporaryTeamSelection> TemporarySelections { get; init; } = [];
    public ActiveTemporaryTeam? ActiveTemporaryTeam { get; init; }
    public ActiveTemporaryTeam? SuspendedStoryTeam { get; init; }

    [JsonPropertyName("red_point")]
    public RedPointSave? RedPoint { get; init; }

    [JsonPropertyName("month_cards")]
    public IReadOnlyList<MonthCardSave> MonthCards { get; init; } = [];

    [JsonPropertyName("charge_purchases")]
    public IReadOnlyList<uint> ChargePurchases { get; init; } = [];

    [JsonPropertyName("dungeons")]
    public DungeonSave? Dungeons { get; init; }

    [JsonPropertyName("wanted")]
    public IReadOnlyList<WantedFinishSave> Wanted { get; init; } = [];

    [JsonPropertyName("wanted_run")]
    public WantedRunSave? WantedRun { get; init; }

    [JsonPropertyName("wanted_progress")]
    public Lunaria.Game.Wanted.WantedProgressState WantedProgress { get; init; } = new();

    [JsonPropertyName("wanted_obtained_gems")]
    public IReadOnlyList<uint> WantedObtainedGems { get; init; } = [];

    [JsonPropertyName("patrol_cooldowns")]
    public IReadOnlyList<PatrolCooldownSave> PatrolCooldowns { get; init; } = [];

    public sealed record ProgressSave
    {
        [JsonPropertyName("team_level")]
        public uint TeamLevel { get; init; }

        [JsonPropertyName("team_exp")]
        public uint TeamExp { get; init; }

        [JsonPropertyName("satiety")]
        public int Satiety { get; init; }

        [JsonPropertyName("stamina")]
        public int Stamina { get; init; }

        [JsonPropertyName("stamina_tick_at")]
        public long StaminaTickAt { get; init; }

        /// <summary>Selected world level. If absent, use the earned tier.</summary>
        [JsonPropertyName("world_level_selection")]
        public uint? WorldLevelSelection { get; init; }
    }

    /// <summary>Null vitals mean the current maximum. Older saves omit this list.</summary>
    public sealed record CharacterVitalSave
    {
        [JsonPropertyName("inst_id")]
        public ulong InstId { get; init; }

        [JsonPropertyName("hp")]
        public int? Hp { get; init; }

        [JsonPropertyName("permanent_liquid")]
        public int? PermanentLiquid { get; init; }
    }

    public sealed record MapSave
    {
        [JsonPropertyName("return_point")]
        public MapReturnPoint? ReturnPoint { get; init; }
        public TaskSpawnPoint? PreparedSpawn { get; init; }
        public TaskSpawnPoint? ArrivedSpawn { get; init; }

        [JsonPropertyName("map_id")]
        public ulong MapId { get; init; }

        [JsonPropertyName("savepoint")]
        public ulong Savepoint { get; init; }

        [JsonPropertyName("unlocked_savepoints")]
        public IReadOnlyList<ulong> UnlockedSavepoints { get; init; } = [];

        [JsonPropertyName("unlocked_teleports")]
        public IReadOnlyList<ulong> UnlockedTeleports { get; init; } = [];

        [JsonPropertyName("x")]
        public int X { get; init; }

        [JsonPropertyName("y")]
        public int Y { get; init; }

        [JsonPropertyName("z")]
        public int Z { get; init; }

        [JsonPropertyName("tracked_targets")]
        public IReadOnlyList<TrackedTargetSave> TrackedTargets { get; init; } = [];
    }

    public sealed record TrackedTargetSave
    {
        [JsonPropertyName("map_id")]
        public ulong MapId { get; init; }

        [JsonPropertyName("tag_id")]
        public ulong TagId { get; init; }

        [JsonPropertyName("tag_type")]
        public uint TagType { get; init; }
    }

    public sealed record TeamSave
    {
        [JsonPropertyName("team_id")]
        public uint TeamId { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; } = "";

        [JsonPropertyName("members")]
        public IReadOnlyList<TeamMemberSave> Members { get; init; } = [];
    }

    public sealed record TeamMemberSave
    {
        [JsonPropertyName("temporary_liquid")]
        public uint TemporaryLiquid { get; init; }

        [JsonPropertyName("slot")]
        public uint Slot { get; init; }

        [JsonPropertyName("inst_id")]
        public ulong InstId { get; init; }

        /// <summary>Catalyst item per gem slot, 0 for an empty slot.</summary>
        [JsonPropertyName("gems")]
        public IReadOnlyList<uint> Gems { get; init; } = [];
    }

    public sealed record SkillGroupSave
    {
        [JsonPropertyName("group")]
        public uint Group { get; init; }

        [JsonPropertyName("level")]
        public uint Level { get; init; }
    }

    public sealed record TalentSave
    {
        [JsonPropertyName("inst_id")]
        public ulong InstId { get; init; }

        [JsonPropertyName("nodes")]
        public IReadOnlyList<TalentNodeSave> Nodes { get; init; } = [];
    }

    public sealed record TalentNodeSave
    {
        [JsonPropertyName("node_id")]
        public uint NodeId { get; init; }

        [JsonPropertyName("level")]
        public uint Level { get; init; }

        [JsonPropertyName("extra_level")]
        public uint ExtraLevel { get; init; }
    }

    public sealed record ItemSave
    {
        [JsonPropertyName("item_id")]
        public uint ItemId { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }

        [JsonPropertyName("is_new")]
        public bool IsNew { get; init; }

        [JsonPropertyName("expire_time")]
        public uint ExpireTime { get; init; }
    }

    public sealed record ItemCdSave
    {
        [JsonPropertyName("cd_type")]
        public uint CdType { get; init; }

        [JsonPropertyName("ready_unix")]
        public long ReadyUnix { get; init; }
    }

    public sealed record MoneySave
    {
        [JsonPropertyName("money_type")]
        public int MoneyType { get; init; }

        [JsonPropertyName("amount")]
        public long Amount { get; init; }
    }

    public sealed record LimitSave
    {
        [JsonPropertyName("group")]
        public uint Group { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }

        [JsonPropertyName("anchor")]
        public long Anchor { get; init; }
    }

    public sealed record ShopSave
    {
        [JsonPropertyName("good")]
        public uint Good { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }

        [JsonPropertyName("anchor")]
        public long Anchor { get; init; }
    }

    public sealed record CollectionSave
    {
        [JsonPropertyName("uniq")]
        public ulong Uniq { get; init; }

        [JsonPropertyName("cfg")]
        public uint Cfg { get; init; }

        [JsonPropertyName("status")]
        public int Status { get; init; }

        [JsonPropertyName("status_time")]
        public long StatusTime { get; init; }

        [JsonPropertyName("block")]
        public ulong Block { get; init; }

        [JsonPropertyName("x")]
        public int X { get; init; }

        [JsonPropertyName("y")]
        public int Y { get; init; }

        [JsonPropertyName("z")]
        public int Z { get; init; }
    }

    public sealed record QuestsSave
    {
        [JsonPropertyName("acceptance")]
        public IReadOnlyList<Lunaria.Game.Tasks.PendingTaskAcceptance> Acceptance { get; init; } = [];
        [JsonPropertyName("tracked")]
        public IReadOnlyList<Lunaria.Game.Tasks.TrackedTaskSelection> Tracked { get; init; } = [];

        [JsonPropertyName("applied_effects")]
        public IReadOnlyList<TaskTargetRefSave> AppliedEffects { get; init; } = [];

        [JsonPropertyName("reported_targets")]
        public IReadOnlyList<TaskTargetRefSave> ReportedTargets { get; init; } = [];

        [JsonPropertyName("local_variables")]
        public IReadOnlyList<Lunaria.Game.Tasks.TaskVariableState> LocalVariables { get; init; } = [];

        [JsonPropertyName("processing")]
        public IReadOnlyList<QuestSave> Processing { get; init; } = [];

        [JsonPropertyName("finished")]
        public IReadOnlyList<QuestRefSave> Finished { get; init; } = [];
    }

    public sealed record QuestSave
    {
        [JsonPropertyName("is_activated")]
        public bool? IsActivated { get; init; }

        [JsonPropertyName("task_type")]
        public uint TaskType { get; init; }

        [JsonPropertyName("task")]
        public uint Task { get; init; }

        [JsonPropertyName("step")]
        public ulong Step { get; init; }

        [JsonPropertyName("actions")]
        public IReadOnlyList<TaskActionSave> Actions { get; init; } = [];

        [JsonPropertyName("save_position")]
        public QuestSavePositionSave? SavePosition { get; init; }
    }

    public sealed record QuestSavePositionSave
    {
        [JsonPropertyName("map_id")]
        public ulong MapId { get; init; }

        [JsonPropertyName("x")]
        public int X { get; init; }

        [JsonPropertyName("y")]
        public int Y { get; init; }

        [JsonPropertyName("z")]
        public int Z { get; init; }
    }

    public sealed record QuestRefSave
    {
        [JsonPropertyName("task_type")]
        public uint TaskType { get; init; }

        [JsonPropertyName("task")]
        public uint Task { get; init; }
    }

    public sealed record TaskActionSave
    {
        [JsonPropertyName("id")]
        public ulong Id { get; init; }

        [JsonPropertyName("progress")]
        public uint Progress { get; init; }

        [JsonPropertyName("max")]
        public uint Max { get; init; }
    }

    public sealed record TaskTargetRefSave
    {
        [JsonPropertyName("task_type")]
        public uint TaskType { get; init; }

        [JsonPropertyName("action")]
        public ulong Action { get; init; }
    }

    public sealed record CaseSave
    {
        [JsonPropertyName("states")]
        public IReadOnlyList<CaseState> States { get; init; } = [];
    }

    public sealed record HouseSave
    {
        [JsonPropertyName("houses")]
        public IReadOnlyList<Managers.HouseState> Houses { get; init; } = [];
        public Managers.HouseSystemState? System { get; init; }

        [JsonPropertyName("shop")]
        public Managers.HouseShopState? Shop { get; init; }
    }

    public sealed record DailyMissionSave
    {
        [JsonPropertyName("day_anchor")]
        public long DayAnchor { get; init; }

        [JsonPropertyName("missions")]
        public IReadOnlyList<DailyMissionEntrySave> Missions { get; init; } = [];

        [JsonPropertyName("claimed_rewards")]
        public IReadOnlyList<uint> ClaimedRewards { get; init; } = [];
    }

    public sealed record DailyMissionEntrySave
    {
        [JsonPropertyName("mission_id")]
        public uint MissionId { get; init; }

        [JsonPropertyName("progress")]
        public uint Progress { get; init; }

        [JsonPropertyName("claimed")]
        public bool Claimed { get; init; }
    }

    public sealed record BattlePassSave
    {
        [JsonPropertyName("passes")]
        public IReadOnlyList<BattlePassEntrySave> Passes { get; init; } = [];
    }

    public sealed record BattlePassEntrySave
    {
        [JsonPropertyName("pass_id")]
        public uint PassId { get; init; }

        [JsonPropertyName("level")]
        public uint Level { get; init; }

        [JsonPropertyName("exp")]
        public uint Exp { get; init; }

        [JsonPropertyName("award_level")]
        public uint AwardLevel { get; init; }
    }

    public sealed record RegionProgressSave
    {
        [JsonPropertyName("subregions")]
        public IReadOnlyList<SubRegionProgressSave> Subregions { get; init; } = [];

        /// <summary>False in saves whose chest and resource objectives counted distinct templates instead of gathers.</summary>
        [JsonPropertyName("gather_counts")]
        public bool GatherCounts { get; init; }
    }

    public sealed record SubRegionProgressSave
    {
        [JsonPropertyName("sub_region_id")]
        public ulong SubRegionId { get; init; }

        [JsonPropertyName("sequences")]
        public IReadOnlyList<SequenceProgressSave> Sequences { get; init; } = [];

        [JsonPropertyName("claimed_values")]
        public IReadOnlyList<uint> ClaimedValues { get; init; } = [];
    }

    public sealed record SequenceProgressSave
    {
        [JsonPropertyName("sequence_id")]
        public uint SequenceId { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }
    }

    public sealed record SilverCreatureSave
    {
        [JsonPropertyName("creatures")]
        public IReadOnlyList<SilverCreatureEntrySave> Creatures { get; init; } = [];

        [JsonPropertyName("in_battle_uniq_id")]
        public ulong InBattleUniqId { get; init; }

        [JsonPropertyName("institute_level")]
        public uint InstituteLevel { get; init; }

        [JsonPropertyName("institute_exp")]
        public uint InstituteExp { get; init; }

        [JsonPropertyName("claimed_level")]
        public uint ClaimedLevel { get; init; }
    }

    public sealed record SilverCreatureEntrySave
    {
        [JsonPropertyName("uniq_id")]
        public ulong UniqId { get; init; }

        [JsonPropertyName("growth_id")]
        public uint GrowthId { get; init; }

        [JsonPropertyName("item_id")]
        public uint ItemId { get; init; }

        [JsonPropertyName("level")]
        public uint Level { get; init; }
    }

    public sealed record BuffSave
    {
        [JsonPropertyName("buff_id")]
        public uint BuffId { get; init; }

        [JsonPropertyName("attach_unix")]
        public long AttachUnix { get; init; }

        /// <summary>Battles left, or -1 when the buff is not battle-counted.</summary>
        [JsonPropertyName("left_battle")]
        public int LeftBattle { get; init; }
    }

    public sealed record RedPointSave
    {
        public IReadOnlyList<uint> Static { get; init; } = [];
        public IReadOnlyList<DynamicRedPointState> Dynamic { get; init; } = [];
        public IReadOnlyList<DynamicRedPointState> Acknowledged { get; init; } = [];
    }

    public sealed record MonthCardSave
    {
        [JsonPropertyName("card_id")]
        public uint CardId { get; init; }

        [JsonPropertyName("overdue_unix")]
        public long OverdueUnix { get; init; }

        [JsonPropertyName("reward_unix")]
        public long RewardUnix { get; init; }

        [JsonPropertyName("last_notice")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public MonthCardExpiryNotice LastNotice { get; init; }
    }

    public sealed record DungeonSave
    {
        [JsonPropertyName("pending_rewards")]
        public IReadOnlyList<Lunaria.Game.Dungeons.DungeonPendingReward> PendingRewards { get; init; } = [];
        [JsonPropertyName("selections")]
        public IReadOnlyList<Lunaria.Game.Dungeons.DungeonRewardSelection> Selections { get; init; } = [];

        [JsonPropertyName("unlocked_groups")]
        public IReadOnlyList<uint> UnlockedGroups { get; init; } = [];
        [JsonPropertyName("finishes")]
        public IReadOnlyList<DungeonFinishSave> Finishes { get; init; } = [];

        [JsonPropertyName("types")]
        public IReadOnlyList<DungeonTypeSave> Types { get; init; } = [];

        [JsonPropertyName("hordes")]
        public IReadOnlyList<HordeSave> Hordes { get; init; } = [];

        [JsonPropertyName("last_horde_settlement")]
        public Lunaria.Game.Dungeons.HordeSettlementReceipt? LastHordeSettlement { get; init; }

        [JsonPropertyName("current")]
        public DungeonCurrentSave? Current { get; init; }
    }

    public sealed record DungeonCurrentSave
    {
        [JsonPropertyName("play_id")]
        public ulong PlayId { get; init; }
        [JsonPropertyName("select_drop_id")]
        public uint SelectDropId { get; init; }
        [JsonPropertyName("continuous_times")]
        public uint ContinuousTimes { get; init; }
        [JsonPropertyName("stamina_paid")]
        public uint StaminaPaid { get; init; }
        [JsonPropertyName("last_completed_battle")]
        public uint LastCompletedBattle { get; init; }
        [JsonPropertyName("training_settled")]
        public bool TrainingSettled { get; init; }
        [JsonPropertyName("dungeon_id")]
        public ulong DungeonId { get; init; }

        [JsonPropertyName("battle_id")]
        public uint BattleId { get; init; }
    }

    public sealed record DungeonFinishSave
    {
        [JsonPropertyName("dungeon_id")]
        public ulong DungeonId { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }
    }

    public sealed record DungeonTypeSave
    {
        [JsonPropertyName("type_id")]
        public uint TypeId { get; init; }

        [JsonPropertyName("used_day")]
        public uint UsedDay { get; init; }

        [JsonPropertyName("used_week")]
        public uint UsedWeek { get; init; }

        [JsonPropertyName("anchor")]
        public long Anchor { get; init; }
    }

    public sealed record HordeSave
    {
        [JsonPropertyName("horde_id")]
        public uint HordeId { get; init; }

        [JsonPropertyName("kill_count")]
        public uint KillCount { get; init; }

        [JsonPropertyName("star_award")]
        public uint StarAward { get; init; }
    }

    public sealed record PatrolCooldownSave
    {
        [JsonPropertyName("cluster_id")]
        public long ClusterId { get; init; }

        [JsonPropertyName("until_unix")]
        public long UntilUnix { get; init; }
    }

    public sealed record WantedFinishSave
    {
        [JsonPropertyName("entry_id")]
        public uint EntryId { get; init; }

        [JsonPropertyName("count")]
        public uint Count { get; init; }
    }

    public sealed record WantedRunSave
    {
        [JsonPropertyName("rewards")]
        public Lunaria.Game.Wanted.WantedRunRewards Rewards { get; init; } = new();
        [JsonPropertyName("effects")]
        public Lunaria.Game.Wanted.WantedEffectRun Effects { get; init; } = new();
        [JsonPropertyName("gems")]
        public Lunaria.Game.Wanted.WantedGemRun Gems { get; init; } = new();

        [JsonPropertyName("unlimited_num")]
        public uint UnlimitedNum { get; init; }
        [JsonPropertyName("suspended")]
        public bool Suspended { get; init; }

        [JsonPropertyName("uid")]
        public ulong Uid { get; init; }

        [JsonPropertyName("next_events")]
        public IReadOnlyList<uint> NextEvents { get; init; } = [];

        [JsonPropertyName("redeemed_steps")]
        public IReadOnlyList<uint> RedeemedSteps { get; init; } = [];

        [JsonPropertyName("entry_id")]
        public uint EntryId { get; init; }

        [JsonPropertyName("route_id")]
        public uint RouteId { get; init; }

        [JsonPropertyName("max_step")]
        public uint MaxStep { get; init; }

        [JsonPropertyName("step")]
        public uint Step { get; init; }

        [JsonPropertyName("current")]
        public WantedStepSave? Current { get; init; }

        [JsonPropertyName("history")]
        public IReadOnlyList<uint> History { get; init; } = [];

        [JsonPropertyName("blesses")]
        public IReadOnlyList<uint> Blesses { get; init; } = [];

        [JsonPropertyName("bionics")]
        public IReadOnlyList<WantedBionicsSave> Bionics { get; init; } = [];

        [JsonPropertyName("relics")]
        public IReadOnlyList<uint> Relics { get; init; } = [];

        [JsonPropertyName("coins_total")]
        public uint CoinsTotal { get; init; }

        [JsonPropertyName("coins_current")]
        public uint CoinsCurrent { get; init; }

        [JsonPropertyName("revive_count")]
        public uint ReviveCount { get; init; }

        [JsonPropertyName("reset_point")]
        public WantedResetPointSave? ResetPoint { get; init; }

        [JsonPropertyName("adventures")]
        public IReadOnlyList<WantedAdventureSave> Adventures { get; init; } = [];

        [JsonPropertyName("cleared_adventure_battlefield")]
        public uint ClearedAdventureBattlefield { get; init; }

        [JsonPropertyName("shops")]
        public IReadOnlyList<Lunaria.Game.Wanted.WantedShopState> Shops { get; init; } = [];
    }

    public sealed record WantedStepSave
    {
        [JsonPropertyName("status")]
        public int Status { get; init; }

        [JsonPropertyName("process_id")]
        public uint ProcessId { get; init; }

        [JsonPropertyName("event_id")]
        public uint EventId { get; init; }

        [JsonPropertyName("event_done")]
        public bool EventDone { get; init; }

        [JsonPropertyName("recovered")]
        public bool Recovered { get; init; }

        [JsonPropertyName("awards")]
        public IReadOnlyList<WantedStepAwardSave> Awards { get; init; } = [];
    }

    public sealed record WantedStepAwardSave
    {
        [JsonPropertyName("refresh_num")]
        public uint RefreshNum { get; init; }
        [JsonPropertyName("gems")]
        public IReadOnlyList<Lunaria.Game.Wanted.WantedGemOffer> Gems { get; init; } = [];
        [JsonPropertyName("uid")]
        public ulong Uid { get; init; }
        [JsonPropertyName("award_id")]
        public uint AwardId { get; init; }

        [JsonPropertyName("type")]
        public uint Type { get; init; }

        [JsonPropertyName("options")]
        public IReadOnlyList<uint> Options { get; init; } = [];

        [JsonPropertyName("chosen")]
        public bool Chosen { get; init; }
    }

    public sealed record WantedBionicsSave
    {
        [JsonPropertyName("entry_id")]
        public uint EntryId { get; init; }

        [JsonPropertyName("uniq_id")]
        public ulong UniqId { get; init; }
    }

    public sealed record WantedResetPointSave
    {
        [JsonPropertyName("id")]
        public uint Id { get; init; }

        [JsonPropertyName("x")]
        public int X { get; init; }

        [JsonPropertyName("y")]
        public int Y { get; init; }

        [JsonPropertyName("z")]
        public int Z { get; init; }
    }

    public sealed record WantedAdventureSave
    {
        [JsonPropertyName("adventure_id")]
        public uint AdventureId { get; init; }

        [JsonPropertyName("content_id")]
        public uint ContentId { get; init; }

        [JsonPropertyName("dialog_id")]
        public uint DialogId { get; init; }

        [JsonPropertyName("option_result")]
        public int OptionResult { get; init; }
    }
}
