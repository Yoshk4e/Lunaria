using Lunaria.Game.Characters;
using Lunaria.Game.Dungeons;
using Lunaria.Game.Inventory;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Shop;
using Lunaria.Game.Wanted;
using Msg;

namespace Lunaria.Game.Player.Persistence.Saves;

internal static class RoleSaveMapper
{
    internal const string CharacterSkinSection = "character_skins";

    public static RoleSaveDocument Capture(Player player) => new() {
        SchemaVersion = CaptureSchemaVersion(player),
        MotiveAppearance = player.Motives.Appearance,
        Equipment = player.Equipment.All,
        GameTimeMinutes = CaptureGameTimeMinutes(player),
        CurrentWeather = CaptureCurrentWeather(player),
        PendingRewardMail = CapturePendingRewardMail(player),
        CompletedSurveys = player.Mails.CompletedSurveys,
        RedeemedCodes = player.RedeemedCodes,
        ReceivedSystemMails = player.ReceivedSystemMails,
        RookieGuides = player.Guides.RookieSave,
        GlobalEvents = player.GlobalEvents.Save,
        ActivityUnlocks = player.Activities.EarlyUnlocks,
        GatheredCollections = CaptureGatheredCollections(player),
        CollectedInstances = player.Collections.CollectedInstances.Order().ToArray(),
        Progress = CaptureProgress(player),
        CharacterVitals = CaptureCharacterVitals(player),
        CharacterSkins = player.Characters.SkinSave,
        Map = CaptureMap(player),
        Teams = CaptureTeams(player),
        CurrentTeam = CaptureCurrentTeam(player),
        UsingMemberSlot = CaptureUsingMemberSlot(player),
        SkillGroups = CaptureSkillGroups(player),
        Talents = CaptureTalents(player),
        Constellations = player.Skills.Constellations.ToDictionary(pair => pair.Key, pair => pair.Value),
        Bag = CaptureBag(player),
        ObtainedItems = player.Bag.Obtained.ToArray(),
        ItemCds = CaptureItemCds(player),
        Wallet = CaptureWallet(player),
        Limits = CaptureLimits(player),
        Shop = CaptureShop(player),
        Store = CaptureStore(player),
        Gacha = CaptureGacha(player),
        Collections = CaptureCollections(player),
        BattleChests = player.Collections.PendingBattleChests,
        Quests = CaptureQuests(player),
        Cases = CaptureCases(player),
        Achievements = CaptureAchievements(player),
        Houses = CaptureHouses(player),
        Profile = player.Profiles.State,
        Settings = player.Settings.State,
        CharacterGuideBook = player.CharacterGuideBook.State,
        Vehicles = player.Vehicles.State,
        ButlerSkills = player.Butlers.State,
        ButlerProduction = player.Butlers.Production,
        Affinity = player.Affinities.Save,
        Memories = player.Memories.Save,
        Expose = player.Expose.Save,
        Crafting = player.Crafting.Save,
        WindRoads = player.WindRoads.Save,
        Interactions = player.Interactions.Save,
        WorldSkills = player.WorldSkills.Save,
        LockPicking = player.LockPicking.Save,
        FavoriteGameplayIds = player.FavoriteGameplayIds,
        RevealedTextMaskIds = player.RevealedTextMaskIds,
        FollowRewards = player.FollowRewards.Save,
        SignGifts = player.SignGifts.Save,
        Newspapers = player.Newspapers.Save,
        Furniture = player.Furniture.Save,
        BlindBoxes = player.BlindBoxes.Save,
        Coffee = player.Coffee.Save,
        Balatro = player.Balatro.Save,
        Abyss = player.Abyss.Save,
        BattleData = player.BattleData.Save,
        Blackboards = player.Blackboards.Save,
        FriendDiscovery = player.FriendDiscovery.Save,
        ChallengeStages = player.ChallengeStages.Save,
        MultiRewards = player.MultiRewards.Save,
        BigMonthCards = player.BigMonthCards.Save,
        Hunts = player.Hunts.Save,
        PlayerLevelRewards = player.PlayerLevelRewards.Save,
        InteriorTasks = player.InteriorTasks.Save,
        Newbies = player.Newbies.Save,
        TaskActivities = player.TaskActivities.Save,
        IntelRisk = player.IntelRisk.State,
        HorseRacing = player.HorseRaces.State,
        DailyMissions = CaptureDailyMissions(player),
        SignIn = CaptureSignIn(player),
        BattlePasses = CaptureBattlePasses(player),
        RegionProgress = CaptureRegionProgress(player),
        SilverCreatures = CaptureSilverCreatures(player),
        Buffs = CaptureBuffs(player),
        TemporarySelections = CaptureTemporarySelections(player),
        ActiveTemporaryTeam = CaptureActiveTemporaryTeam(player),
        SuspendedStoryTeam = CaptureSuspendedStoryTeam(player),
        RedPoint = CaptureRedPoint(player),
        MonthCards = CaptureMonthCards(player),
        ChargePurchases = CaptureChargePurchases(player),
        Dungeons = CaptureDungeons(player),
        Wanted = CaptureWanted(player),
        WantedRun = CaptureWantedRun(player),
        WantedProgress = player.Wanted.Progress,
        WantedObtainedGems = player.Wanted.ObtainedGems.Order().ToArray(),
        PatrolCooldowns = CapturePatrolCooldowns(player)
    };

    internal static readonly SaveSection[] Sections = [
        new("Vehicles", player => System.Text.Json.JsonSerializer.Serialize(player.Vehicles.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Vehicles))),
        new("ButlerSkills", player => System.Text.Json.JsonSerializer.Serialize(player.Butlers.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Butlers))),
        new("ButlerProduction", player => System.Text.Json.JsonSerializer.Serialize(player.Butlers.Production, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Butlers))),
        new("Affinity", player => System.Text.Json.JsonSerializer.Serialize(player.Affinities.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Affinities))),
        new("Memories", player => System.Text.Json.JsonSerializer.Serialize(player.Memories.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Memories))),
        new("Expose", player => System.Text.Json.JsonSerializer.Serialize(player.Expose.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Expose))),
        new("Crafting", player => System.Text.Json.JsonSerializer.Serialize(player.Crafting.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Crafting))),
        new("WindRoads", player => System.Text.Json.JsonSerializer.Serialize(player.WindRoads.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.WindRoads))),
        new("Interactions", player => System.Text.Json.JsonSerializer.Serialize(player.Interactions.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Interactions))),
        new("WorldSkills", player => System.Text.Json.JsonSerializer.Serialize(player.WorldSkills.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.WorldSkills))),
        new("LockPicking", player => System.Text.Json.JsonSerializer.Serialize(player.LockPicking.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.LockPicking))),
        new("FavoriteGameplayIds", player => System.Text.Json.JsonSerializer.Serialize(player.FavoriteGameplayIds, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.FavoriteGameplayIds))),
        new("RevealedTextMaskIds", player => System.Text.Json.JsonSerializer.Serialize(player.RevealedTextMaskIds, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.RevealedTextMaskIds))),
        new("FollowRewards", player => System.Text.Json.JsonSerializer.Serialize(player.FollowRewards.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.FollowRewards))),
        new("SignGifts", player => System.Text.Json.JsonSerializer.Serialize(player.SignGifts.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.SignGifts))),
        new("Newspapers", player => System.Text.Json.JsonSerializer.Serialize(player.Newspapers.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Newspapers))),
        new("Furniture", player => System.Text.Json.JsonSerializer.Serialize(player.Furniture.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Furniture))),
        new("BlindBoxes", player => System.Text.Json.JsonSerializer.Serialize(player.BlindBoxes.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.BlindBoxes))),
        new("Coffee", player => System.Text.Json.JsonSerializer.Serialize(player.Coffee.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Coffee))),
        new("Balatro", player => System.Text.Json.JsonSerializer.Serialize(player.Balatro.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Balatro))),
        new("Abyss", player => System.Text.Json.JsonSerializer.Serialize(player.Abyss.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Abyss))),
        new("BattleData", player => System.Text.Json.JsonSerializer.Serialize(player.BattleData.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.BattleData))),
        new("Blackboards", player => System.Text.Json.JsonSerializer.Serialize(player.Blackboards.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Blackboards))),
        new("FriendDiscovery", player => System.Text.Json.JsonSerializer.Serialize(player.FriendDiscovery.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.FriendDiscovery))),
        new("ChallengeStages", player => System.Text.Json.JsonSerializer.Serialize(player.ChallengeStages.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.ChallengeStages))),
        new("MultiRewards", player => System.Text.Json.JsonSerializer.Serialize(player.MultiRewards.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.MultiRewards))),
        new("BigMonthCards", player => System.Text.Json.JsonSerializer.Serialize(player.BigMonthCards.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.BigMonthCards))),
        new("Hunts", player => System.Text.Json.JsonSerializer.Serialize(player.Hunts.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Hunts))),
        new("PlayerLevelRewards", player => System.Text.Json.JsonSerializer.Serialize(player.PlayerLevelRewards.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.PlayerLevelRewards))),
        new("InteriorTasks", player => System.Text.Json.JsonSerializer.Serialize(player.InteriorTasks.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.InteriorTasks))),
        new("Newbies", player => System.Text.Json.JsonSerializer.Serialize(player.Newbies.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Newbies))),
        new("TaskActivities", player => System.Text.Json.JsonSerializer.Serialize(player.TaskActivities.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.TaskActivities))),
        new("IntelRisk", player => System.Text.Json.JsonSerializer.Serialize(player.IntelRisk.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.IntelRisk))),
        new("HorseRacing", player => System.Text.Json.JsonSerializer.Serialize(player.HorseRaces.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.HorseRaces))),
        new("CharacterGuideBook", player => System.Text.Json.JsonSerializer.Serialize(player.CharacterGuideBook.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.CharacterGuideBook))),
        new("Settings", player => System.Text.Json.JsonSerializer.Serialize(player.Settings.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Settings))),
        new("Profile", player => System.Text.Json.JsonSerializer.Serialize(player.Profiles.State, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Profiles))),
        new("rookie_guides", player => System.Text.Json.JsonSerializer.Serialize(player.Guides.RookieSave, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Guides))),
        new("global_events", player => System.Text.Json.JsonSerializer.Serialize(player.GlobalEvents.Save, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.GlobalEvents))),
        new("activity_unlocks", player => System.Text.Json.JsonSerializer.Serialize(player.Activities.EarlyUnlocks, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Activities))),
        new("completed_surveys", player => System.Text.Json.JsonSerializer.Serialize(player.Mails.CompletedSurveys, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Mails))),
        new("redeemed_codes", player => System.Text.Json.JsonSerializer.Serialize(player.RedeemedCodes, SaveJson.Options),
            player => player.Changes.IsChanged(Player.TrackingKeys.RedeemedCodes)),
        new("received_system_mails", player => System.Text.Json.JsonSerializer.Serialize(player.ReceivedSystemMails, SaveJson.Options),
            player => player.Changes.IsChanged(Player.TrackingKeys.ReceivedSystemMails)),
        new("equipment", player => System.Text.Json.JsonSerializer.Serialize(player.Equipment.All, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Equipment))),
        new("motive_appearance", player => System.Text.Json.JsonSerializer.Serialize(player.Motives.Appearance, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Motives))),
        new("schema_version", player => System.Text.Json.JsonSerializer.Serialize(CaptureSchemaVersion(player), SaveJson.Options),
            player => false),
        new("GameTimeMinutes", player => System.Text.Json.JsonSerializer.Serialize(CaptureGameTimeMinutes(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.GameTimeMinutes))),
        new("CurrentWeather", player => System.Text.Json.JsonSerializer.Serialize(CaptureCurrentWeather(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.CurrentWeather))),
        new("pending_reward_mail", player => System.Text.Json.JsonSerializer.Serialize(CapturePendingRewardMail(player), SaveJson.Options),
            player => player.Changes.IsChanged(Player.TrackingKeys.PendingRewardMail)),
        new("GatheredCollections", player => System.Text.Json.JsonSerializer.Serialize(CaptureGatheredCollections(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Collections))),
        new("CollectedInstances", player => System.Text.Json.JsonSerializer.Serialize(player.Collections.CollectedInstances.Order().ToArray(), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Collections))),
        new("progress", player => System.Text.Json.JsonSerializer.Serialize(CaptureProgress(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Progress))),
        new("character_vitals", player => System.Text.Json.JsonSerializer.Serialize(CaptureCharacterVitals(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Characters))),
        new(CharacterSkinSection, player => System.Text.Json.JsonSerializer.Serialize(player.Characters.SkinSave, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Characters))),
        new("map", player => System.Text.Json.JsonSerializer.Serialize(CaptureMap(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Map))),
        new("teams", player => System.Text.Json.JsonSerializer.Serialize(CaptureTeams(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Teams))),
        new("current_team", player => System.Text.Json.JsonSerializer.Serialize(CaptureCurrentTeam(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Teams))),
        new("using_member_slot", player => System.Text.Json.JsonSerializer.Serialize(CaptureUsingMemberSlot(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Teams))),
        new("skill_groups", player => System.Text.Json.JsonSerializer.Serialize(CaptureSkillGroups(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Skills))),
        new("talents", player => System.Text.Json.JsonSerializer.Serialize(CaptureTalents(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Skills))),
        new("constellations", player => System.Text.Json.JsonSerializer.Serialize(player.Skills.Constellations, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Skills))),
        new("bag", player => System.Text.Json.JsonSerializer.Serialize(CaptureBag(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Bag))),
        new("obtained_items", player => System.Text.Json.JsonSerializer.Serialize(player.Bag.Obtained, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Bag))),
        new("item_cds", player => System.Text.Json.JsonSerializer.Serialize(CaptureItemCds(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Cooldowns))),
        new("wallet", player => System.Text.Json.JsonSerializer.Serialize(CaptureWallet(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Wallet))),
        new("limits", player => System.Text.Json.JsonSerializer.Serialize(CaptureLimits(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Limits))),
        new("shop", player => System.Text.Json.JsonSerializer.Serialize(CaptureShop(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Shop))),
        new("store", player => System.Text.Json.JsonSerializer.Serialize(CaptureStore(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Store))),
        new("gacha", player => System.Text.Json.JsonSerializer.Serialize(CaptureGacha(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Gacha))),
        new("collections", player => System.Text.Json.JsonSerializer.Serialize(CaptureCollections(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Collections))),
        new("battle_chests", player => System.Text.Json.JsonSerializer.Serialize(player.Collections.PendingBattleChests, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Collections))),
        new("quests", player => System.Text.Json.JsonSerializer.Serialize(CaptureQuests(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Tasks))),
        new("cases", player => System.Text.Json.JsonSerializer.Serialize(CaptureCases(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Cases))),
        new("achievements", player => System.Text.Json.JsonSerializer.Serialize(CaptureAchievements(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Achievements))),
        new("houses", player => System.Text.Json.JsonSerializer.Serialize(CaptureHouses(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Houses))),
        new("daily_missions", player => System.Text.Json.JsonSerializer.Serialize(CaptureDailyMissions(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.DailyMissions))),
        new("signin", player => System.Text.Json.JsonSerializer.Serialize(CaptureSignIn(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.SignIn))),
        new("battle_passes", player => System.Text.Json.JsonSerializer.Serialize(CaptureBattlePasses(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.BattlePasses))),
        new("region_progress", player => System.Text.Json.JsonSerializer.Serialize(CaptureRegionProgress(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.RegionProgress))),
        new("silver_creatures", player => System.Text.Json.JsonSerializer.Serialize(CaptureSilverCreatures(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.SilverCreatures))),
        new("buffs", player => System.Text.Json.JsonSerializer.Serialize(CaptureBuffs(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Buffs))),
        new("TemporarySelections", player => System.Text.Json.JsonSerializer.Serialize(CaptureTemporarySelections(player), SaveJson.Options),
            player => player.Changes.IsChanged(Player.TrackingKeys.TemporarySelections)),
        new("ActiveTemporaryTeam", player => System.Text.Json.JsonSerializer.Serialize(CaptureActiveTemporaryTeam(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.ActiveTemporaryTeam))),
        new("SuspendedStoryTeam", player => System.Text.Json.JsonSerializer.Serialize(CaptureSuspendedStoryTeam(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.SuspendedStoryTeam))),
        new("red_point", player => System.Text.Json.JsonSerializer.Serialize(CaptureRedPoint(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.RedPoints))),
        new("month_cards", player => System.Text.Json.JsonSerializer.Serialize(CaptureMonthCards(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.MonthCards))),
        new("charge_purchases", player => System.Text.Json.JsonSerializer.Serialize(CaptureChargePurchases(player), SaveJson.Options),
            player => player.Changes.IsChanged(Player.TrackingKeys.BoughtMoneyPacks)),
        new("dungeons", player => System.Text.Json.JsonSerializer.Serialize(CaptureDungeons(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Dungeons))),
        new("wanted", player => System.Text.Json.JsonSerializer.Serialize(CaptureWanted(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Wanted))),
        new("wanted_run", player => System.Text.Json.JsonSerializer.Serialize(CaptureWantedRun(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Wanted))),
        new("wanted_progress", player => System.Text.Json.JsonSerializer.Serialize(player.Wanted.Progress, SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Wanted))),
        new("wanted_obtained_gems",
            player => System.Text.Json.JsonSerializer.Serialize(player.Wanted.ObtainedGems.Order().ToArray(), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Wanted))),
        new("patrol_cooldowns", player => System.Text.Json.JsonSerializer.Serialize(CapturePatrolCooldowns(player), SaveJson.Options),
            player => player.Changes.IsChanged(nameof(Player.Battles)))
    ];

    internal static int CaptureSchemaVersion(Player player) =>
        RoleSaveMigrations.CurrentVersion;

    internal static uint CaptureGameTimeMinutes(Player player) =>
        player.GameTimeMinutes;

    internal static uint? CaptureCurrentWeather(Player player) =>
        (uint)player.CurrentWeather;

    internal static IReadOnlyList<IReadOnlyList<ItemGrant>> CapturePendingRewardMail(Player player) =>
        player.PendingRewardMail.Select(batch => (IReadOnlyList<Lunaria.Game.Resources.ItemGrant>)batch.ToArray()).ToArray();

    internal static IReadOnlyList<uint> CaptureGatheredCollections(Player player) =>
        player.Collections.Gathered.ToList();

    internal static RoleSaveDocument.ProgressSave? CaptureProgress(Player player) =>
        new RoleSaveDocument.ProgressSave {
            TeamLevel = player.Progress.TeamLevel,
            TeamExp = player.Progress.TeamExp,
            Satiety = player.Progress.Satiety,
            Stamina = player.Progress.Stamina,
            StaminaTickAt = player.Progress.StaminaTickAt.ToUnixTimeSeconds(),
            WorldLevelSelection = player.Progress.WorldLevel == player.Progress.EarnedWorldLevel ? null : player.Progress.WorldLevel
        };

    internal static IReadOnlyList<RoleSaveDocument.CharacterVitalSave> CaptureCharacterVitals(Player player) =>
        player.Characters.Vitals()
            .Where(vital => vital.Hp is not null || vital.PermanentLiquid is not null)
            .Select(vital => new RoleSaveDocument.CharacterVitalSave {
                InstId = vital.InstId,
                Hp = vital.Hp,
                PermanentLiquid = vital.PermanentLiquid
            })
            .ToList();

    internal static RoleSaveDocument.MapSave? CaptureMap(Player player) =>
        new RoleSaveDocument.MapSave {
            MapId = player.Map.MapId,
            ReturnPoint = player.Map.ReturnPoint,
            PreparedSpawn = player.Map.PreparedSpawn,
            ArrivedSpawn = player.Map.ArrivedSpawn,
            Savepoint = player.Map.Savepoint,
            UnlockedSavepoints = player.Map.UnlockedSavepoints.ToList(),
            UnlockedTeleports = player.Map.UnlockedTeleports.ToList(),
            X = player.Map.Position.X,
            Y = player.Map.Position.Y,
            Z = player.Map.Position.Z,
            TrackedTargets = player.Map.TrackedTargets
                .Select(target => new RoleSaveDocument.TrackedTargetSave {
                    MapId = target.MapId,
                    TagId = target.TagId,
                    TagType = target.TagType
                })
                .ToList()
        };

    internal static IReadOnlyList<RoleSaveDocument.TeamSave> CaptureTeams(Player player) =>
        player.Teams.All
            .Select(team => new RoleSaveDocument.TeamSave {
                TeamId = team.TeamId,
                Name = team.Name,
                Members = team.Members
                    .Select(m => new RoleSaveDocument.TeamMemberSave {
                        Slot = m.Slot, InstId = m.InstId, Gems = m.Gems.ToList(), TemporaryLiquid = m.TemporaryLiquid
                    })
                    .ToList()
            })
            .ToList();

    internal static uint CaptureCurrentTeam(Player player) =>
        player.Teams.Current;

    internal static uint CaptureUsingMemberSlot(Player player) =>
        player.Teams.UsingMemberSlot;

    internal static IReadOnlyList<RoleSaveDocument.SkillGroupSave> CaptureSkillGroups(Player player) =>
        player.Skills.SkillGroups()
            .Select(pair => new RoleSaveDocument.SkillGroupSave { Group = pair.Group, Level = pair.Level })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.TalentSave> CaptureTalents(Player player) =>
        player.Skills.Talents()
            .Select(pair => new RoleSaveDocument.TalentSave {
                InstId = pair.InstId,
                Nodes = pair.State.Nodes.Values.Select(node => new RoleSaveDocument.TalentNodeSave {
                    NodeId = node.NodeId,
                    Level = node.Level,
                    ExtraLevel = node.ExtraLevel
                }).ToList()
            })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.ItemSave> CaptureBag(Player player) =>
        player.Bag.All()
            .Select(stack => new RoleSaveDocument.ItemSave {
                ItemId = stack.ItemId,
                Count = stack.Count,
                IsNew = stack.IsNew,
                ExpireTime = stack.ExpireTime
            })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.ItemCdSave> CaptureItemCds(Player player) =>
        player.Cooldowns.Active()
            .Select(cd => new RoleSaveDocument.ItemCdSave {
                CdType = cd.CdType,
                ReadyUnix = cd.ReadyUnix
            })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.MoneySave> CaptureWallet(Player player) =>
        player.Wallet.All()
            .Select(pair => new RoleSaveDocument.MoneySave { MoneyType = pair.MoneyType, Amount = pair.Amount })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.LimitSave> CaptureLimits(Player player) =>
        player.Limits.Entries
            .Select(pair => new RoleSaveDocument.LimitSave {
                Group = pair.Key,
                Count = pair.Value.Count,
                Anchor = pair.Value.Anchor.ToUnixTimeSeconds()
            })
            .ToList();

    internal static IReadOnlyList<RoleSaveDocument.ShopSave> CaptureShop(Player player) =>
        CapturePurchases(player.Shop.Entries);

    internal static IReadOnlyList<RoleSaveDocument.ShopSave> CaptureStore(Player player) =>
        CapturePurchases(player.Store.Entries);

    private static List<RoleSaveDocument.ShopSave> CapturePurchases(IReadOnlyDictionary<uint, ShopPurchase> entries) =>
        entries
            .Select(pair => new RoleSaveDocument.ShopSave {
                Good = pair.Key,
                Count = pair.Value.Count,
                Anchor = pair.Value.Anchor.ToUnixTimeSeconds()
            })
            .ToList();

    internal static Lunaria.Game.Gacha.GachaSave CaptureGacha(Player player) => player.Gacha.Save;

    internal static IReadOnlyList<RoleSaveDocument.CollectionSave> CaptureCollections(Player player) =>
        player.Collections.Entries
            .Select(pair => new RoleSaveDocument.CollectionSave {
                Uniq = pair.Value.Uniq,
                Cfg = pair.Value.Cfg,
                Status = (int)pair.Value.Status,
                StatusTime = pair.Value.StatusTime.ToUnixTimeSeconds(),
                Block = pair.Value.Block,
                X = pair.Value.X,
                Y = pair.Value.Y,
                Z = pair.Value.Z
            })
            .ToList();

    internal static RoleSaveDocument.QuestsSave? CaptureQuests(Player player) =>
        new RoleSaveDocument.QuestsSave {
            LocalVariables = player.Tasks.PersistentVariables,
            Acceptance = player.Tasks.PendingAcceptance,
            Tracked = player.Tasks.TrackedTasks,
            AppliedEffects = player.Tasks.AppliedEffects
                .Select(e => new RoleSaveDocument.TaskTargetRefSave { TaskType = e.Type, Action = e.Action }).ToArray(),
            ReportedTargets = player.Tasks.ReportedTargets
                .Select(e => new RoleSaveDocument.TaskTargetRefSave { TaskType = e.Type, Action = e.Action }).ToArray(),
            Processing = player.Tasks.Processing.Values
                .OrderBy(state => state.Type).ThenBy(state => state.TaskId)
                .Select(state => new RoleSaveDocument.QuestSave {
                    IsActivated = state.IsActivated,
                    TaskType = state.Type,
                    Task = state.TaskId,
                    Step = state.CurrentStep.StepId,
                    Actions = state.CurrentStep.Actions
                        .Select(pair => new RoleSaveDocument.TaskActionSave {
                            Id = pair.Key,
                            Progress = pair.Value.Progress,
                            Max = pair.Value.MaxProgress
                        })
                        .ToList(),
                    SavePosition = state.SavePosition is { } point ?
                        new RoleSaveDocument.QuestSavePositionSave { MapId = point.MapId, X = point.X, Y = point.Y, Z = point.Z } : null
                })
                .ToList(),
            Finished = player.Tasks.Finished
                .Select(row => new RoleSaveDocument.QuestRefSave {
                    TaskType = row.Type,
                    Task = row.Id
                })
                .ToList()
        };

    internal static RoleSaveDocument.CaseSave? CaptureCases(Player player) =>
        new RoleSaveDocument.CaseSave {
            States = player.Cases.States.Values.ToArray()
        };

    internal static Managers.AchievementSave CaptureAchievements(Player player) => player.Achievements.Save;

    internal static RoleSaveDocument.HouseSave? CaptureHouses(Player player) =>
        new RoleSaveDocument.HouseSave {
            Houses = player.Houses.Houses.Values.ToArray(),
            System = player.Houses.System,
            Shop = player.Houses.Shop
        };

    internal static RoleSaveDocument.DailyMissionSave? CaptureDailyMissions(Player player) =>
        new RoleSaveDocument.DailyMissionSave {
            DayAnchor = player.DailyMissions.DayAnchor.ToUnixTimeSeconds(),
            Missions = player.DailyMissions.Missions.Values
                .OrderBy(state => state.MissionId)
                .Select(state => new RoleSaveDocument.DailyMissionEntrySave {
                    MissionId = state.MissionId,
                    Progress = state.Progress,
                    Claimed = state.Claimed
                })
                .ToList(),
            ClaimedRewards = player.DailyMissions.ClaimedRewards.ToList()
        };

    internal static Managers.SignInSave CaptureSignIn(Player player) => player.SignIn.Save;

    internal static RoleSaveDocument.BattlePassSave? CaptureBattlePasses(Player player) =>
        new RoleSaveDocument.BattlePassSave {
            Passes = player.BattlePasses.Passes.Select(pair => new RoleSaveDocument.BattlePassEntrySave {
                PassId = pair.Key,
                Level = pair.Value.Level,
                Exp = pair.Value.Exp,
                AwardLevel = pair.Value.AwardLevel
            }).ToList()
        };

    internal static RoleSaveDocument.RegionProgressSave? CaptureRegionProgress(Player player) =>
        new RoleSaveDocument.RegionProgressSave {
            GatherCounts = true,
            Subregions = player.RegionProgress.Subregions.Values
                .Select(state => new RoleSaveDocument.SubRegionProgressSave {
                    SubRegionId = state.SubRegionId,
                    Sequences = state.Sequences.Select(pair => new RoleSaveDocument.SequenceProgressSave {
                        SequenceId = pair.Key,
                        Count = pair.Value
                    }).ToList(),
                    ClaimedValues = state.ClaimedValues.ToList()
                })
                .ToList()
        };

    internal static RoleSaveDocument.SilverCreatureSave? CaptureSilverCreatures(Player player) =>
        new RoleSaveDocument.SilverCreatureSave {
            Creatures = player.SilverCreatures.Creatures.Values
                .Select(creature => new RoleSaveDocument.SilverCreatureEntrySave {
                    UniqId = creature.UniqId,
                    GrowthId = creature.GrowthId,
                    ItemId = creature.ItemId,
                    Level = creature.Level
                })
                .ToList(),
            InBattleUniqId = player.SilverCreatures.InBattleUniqId,
            InstituteLevel = player.SilverCreatures.InstituteLevel,
            InstituteExp = player.SilverCreatures.InstituteExp,
            ClaimedLevel = player.SilverCreatures.ClaimedLevel
        };

    internal static IReadOnlyList<RoleSaveDocument.BuffSave> CaptureBuffs(Player player) =>
        player.Buffs.Buffs.Values
            .Select(buff => new RoleSaveDocument.BuffSave {
                BuffId = buff.BuffId,
                AttachUnix = buff.AttachedAt.ToUnixTimeSeconds(),
                LeftBattle = buff.LeftBattle
            })
            .ToList();

    internal static IReadOnlyList<TemporaryTeamSelection> CaptureTemporarySelections(Player player) =>
        player.TemporarySelections.ToArray();

    internal static ActiveTemporaryTeam? CaptureActiveTemporaryTeam(Player player) =>
        player.ActiveTemporaryTeam;

    internal static ActiveTemporaryTeam? CaptureSuspendedStoryTeam(Player player) =>
        player.SuspendedStoryTeam;

    internal static RoleSaveDocument.RedPointSave? CaptureRedPoint(Player player) =>
        new RoleSaveDocument.RedPointSave {
            Static = player.RedPoints.Static.Order().ToArray(),
            Dynamic = player.RedPoints.Dynamic.ToArray(),
            Acknowledged = player.RedPoints.Acknowledged.ToArray()
        };

    internal static IReadOnlyList<RoleSaveDocument.MonthCardSave> CaptureMonthCards(Player player) =>
        player.MonthCards.Cards.Values
            .Select(card => new RoleSaveDocument.MonthCardSave {
                CardId = card.CardId,
                OverdueUnix = card.OverdueAt.ToUnixTimeSeconds(),
                RewardUnix = card.RewardAt.ToUnixTimeSeconds(),
                LastNotice = card.LastNotice
            })
            .ToList();

    internal static IReadOnlyList<uint> CaptureChargePurchases(Player player) =>
        player.BoughtMoneyPacks.Order().ToList();

    internal static RoleSaveDocument.DungeonSave? CaptureDungeons(Player player) =>
        new RoleSaveDocument.DungeonSave {
            PendingRewards = player.Dungeons.PendingRewards.ToArray(),
            LastHordeSettlement = player.Dungeons.LastHordeSettlement,
            Selections = player.Dungeons.Selections.Values.ToArray(),
            UnlockedGroups = player.Dungeons.UnlockedGroups.Order().ToArray(),
            Finishes = player.Dungeons.Finishes
                .Select(pair => new RoleSaveDocument.DungeonFinishSave {
                    DungeonId = pair.Key,
                    Count = pair.Value
                })
                .ToList(),
            Types = player.Dungeons.Types.Values
                .Select(state => new RoleSaveDocument.DungeonTypeSave {
                    TypeId = state.TypeId,
                    UsedDay = state.UsedDay,
                    UsedWeek = state.UsedWeek,
                    Anchor = state.Anchor.ToUnixTimeSeconds()
                })
                .ToList(),
            Hordes = player.Dungeons.Hordes.Values
                .Select(horde => new RoleSaveDocument.HordeSave {
                    HordeId = horde.HordeId,
                    KillCount = horde.KillCount,
                    StarAward = horde.StarAward
                })
                .ToList(),
            Current = player.Dungeons.Current is { } current ?
                new RoleSaveDocument.DungeonCurrentSave {
                    DungeonId = current.DungeonId,
                    BattleId = current.BattleId, PlayId = current.PlayId, SelectDropId = current.SelectDropId,
                    ContinuousTimes = current.ContinuousTimes, StaminaPaid = current.StaminaPaid,
                    LastCompletedBattle = current.LastCompletedBattle,
                    TrainingSettled = current.TrainingSettled
                } :
                null
        };

    internal static IReadOnlyList<RoleSaveDocument.WantedFinishSave> CaptureWanted(Player player) =>
        player.Wanted.Finishes
            .Select(pair => new RoleSaveDocument.WantedFinishSave {
                EntryId = pair.Key,
                Count = pair.Value
            })
            .ToList();

    internal static RoleSaveDocument.WantedRunSave? CaptureWantedRun(Player player) =>
        ToWantedRunSave(player.Wanted.CaptureRun());

    internal static IReadOnlyList<RoleSaveDocument.PatrolCooldownSave> CapturePatrolCooldowns(Player player) =>
        player.Battles.PatrolCooldownEnds
            .Select(pair => new RoleSaveDocument.PatrolCooldownSave {
                ClusterId = pair.Key,
                UntilUnix = pair.Value.ToUnixTimeSeconds()
            })
            .ToList();

    /// <summary>Load the roster before resolving saved team and talent instance IDs.</summary>
    public static void Apply(Player player, RoleSaveDocument document)
    {
        player.Motives.LoadAppearance(document.MotiveAppearance);
        player.Guides.LoadRookies(document.RookieGuides);
        player.GlobalEvents.Load(document.GlobalEvents);
        player.Mails.LoadCompletedSurveys(document.CompletedSurveys);
        player.Equipment.Load(document.Equipment, uid => player.Characters.Get(uid)?.Level, player.Guid);
        player.Skills.LoadConstellations(document.Constellations, player.Characters);

        if (document.Progress is { } progress)
        {
            player.Progress.Load(
                progress.TeamLevel,
                progress.TeamExp,
                progress.Satiety,
                progress.Stamina,
                DateTimeOffset.FromUnixTimeSeconds(progress.StaminaTickAt),
                progress.WorldLevelSelection);
        }

        if (document.Map is { } map)
        {
            player.Map.Load(
                map.MapId,
                map.Savepoint,
                map.UnlockedSavepoints,
                map.UnlockedTeleports,
                (map.X, map.Y, map.Z),
                map.TrackedTargets.Select(target => (target.MapId, target.TagId, target.TagType)),
                map.ReturnPoint, map.PreparedSpawn, map.ArrivedSpawn);
        }

        player.Characters.LoadVitals(document.CharacterVitals
            .Select(vital => (vital.InstId, vital.Hp, vital.PermanentLiquid)));
        player.Characters.LoadSkins(document.CharacterSkins);

        player.Teams.Load(
            document.Teams.Select(ToTeamState),
            document.CurrentTeam,
            document.UsingMemberSlot,
            player.Characters);

        player.Skills.Load(
            document.SkillGroups.Select(row => (row.Group, row.Level)),
            document.Talents.Select(row => (row.InstId, new TalentState(
                row.Nodes.Select(node => new TalentNodeState(node.NodeId, node.Level, node.ExtraLevel))))),
            player.Characters);
        foreach (var character in player.Characters.All)
            player.RefreshExtraSkillLevels(character.InstId);

        player.Bag.Load(document.Bag.Select(row => new ItemStack {
            ItemId = row.ItemId,
            Count = row.Count,
            IsNew = row.IsNew,
            ExpireTime = row.ExpireTime
        }), document.ObtainedItems);

        player.Cooldowns.Load(document.ItemCds.Select(row => (row.CdType, row.ReadyUnix)));

        player.Wallet.Load(document.Wallet.Select(row => (row.MoneyType, row.Amount)));

        player.Limits.Load(document.Limits.Select(row =>
            (row.Group, row.Count, DateTimeOffset.FromUnixTimeSeconds(row.Anchor))));

        player.Shop.Load(document.Shop.Select(row =>
            (row.Good, row.Count, DateTimeOffset.FromUnixTimeSeconds(row.Anchor))));

        player.Store.Load(document.Store.Select(row =>
            (row.Good, row.Count, DateTimeOffset.FromUnixTimeSeconds(row.Anchor))));

        player.Gacha.Load(document.Gacha);

        player.Collections.Load(document.Collections.Select(row =>
            (row.Uniq, row.Cfg, row.Status,
                DateTimeOffset.FromUnixTimeSeconds(row.StatusTime), row.Block,
                (row.X, row.Y, row.Z))));
        player.Collections.LoadGathered(document.GatheredCollections);
        player.Collections.LoadCollectedInstances(document.CollectedInstances);
        player.Collections.LoadBattleChests(document.BattleChests);
        player.RestoreGameTime(document.GameTimeMinutes);
        player.LoadWeather(document.CurrentWeather);
        player.LoadPendingRewardMail(document.PendingRewardMail);
        player.LoadRedeemedCodes(document.RedeemedCodes);
        player.LoadReceivedSystemMails(document.ReceivedSystemMails);

        player.Tasks.Load(
            document.Quests?.Processing.Select(row =>
                (row.TaskType, row.Task, row.Step,
                    row.Actions.Select(action => (action.Id, action.Progress, action.Max)))) ?? [],
            document.Quests?.Finished.Select(row => (row.TaskType, row.Task)) ?? []);
        player.Tasks.LoadAppliedEffects(document.Quests?.AppliedEffects.Select(e => (e.TaskType, e.Action)) ?? []);
        player.Tasks.LoadActivation(document.Quests?.Processing.Where(row => row.IsActivated.HasValue)
            .Select(row => new Lunaria.Game.Tasks.TaskActivationState(row.TaskType, row.Task, row.IsActivated!.Value)) ?? []);
        foreach (var row in document.Quests?.Processing ?? [])
            if (row.SavePosition is { } point)
                player.Tasks.LoadSavePosition(row.TaskType, row.Task, new(point.MapId, point.X, point.Y, point.Z));
        player.Tasks.LoadVariables(document.Quests?.LocalVariables ?? []);
        player.Tasks.LoadTracking(document.Quests?.Tracked ?? []);
        player.Tasks.LoadAcceptance(document.Quests?.Acceptance ?? []);
        player.Tasks.LoadReportedTargets(document.Quests?.ReportedTargets.Select(e => (e.TaskType, e.Action)) ?? []);
        player.RestoreCompletedStoryReturn();
        player.ClearTaskEvents();

        player.Cases.Load(document.Cases?.States ?? []);

        player.Achievements.Load(document.Achievements);

        player.Houses.Load(document.Houses?.Houses ?? [], document.Houses?.System);
        player.Houses.LoadShop(document.Houses?.Shop);
        player.Profiles.Load(document.Profile);
        player.Settings.Load(document.Settings);
        player.CharacterGuideBook.Load(document.CharacterGuideBook);
        player.Vehicles.Load(document.Vehicles, player.Guid);
        player.Butlers.Load(document.ButlerSkills);
        player.Affinities.Load(document.Affinity, uid => player.Characters.Get(uid)?.CharacterId);
        player.Memories.Load(document.Memories);
        player.Expose.Load(document.Expose);
        player.Crafting.Load(document.Crafting);
        player.WindRoads.Load(document.WindRoads);
        player.Interactions.Load(document.Interactions);
        player.WorldSkills.Load(document.WorldSkills);
        player.LockPicking.Load(document.LockPicking);
        player.LoadClientRecords(document.FavoriteGameplayIds, document.RevealedTextMaskIds);
        player.FollowRewards.Load(document.FollowRewards);
        player.SignGifts.Load(document.SignGifts);
        player.Newspapers.Load(document.Newspapers);
        player.Furniture.Load(document.Furniture, player.Houses.IsOwned);
        player.BlindBoxes.Load(document.BlindBoxes);
        player.Coffee.Load(document.Coffee);
        player.Balatro.Load(document.Balatro);
        player.Abyss.Load(document.Abyss);
        player.BattleData.Load(document.BattleData);
        player.Blackboards.Load(document.Blackboards);
        player.FriendDiscovery.Load(document.FriendDiscovery);
        player.ChallengeStages.Load(document.ChallengeStages);
        player.MultiRewards.Load(document.MultiRewards);
        player.BigMonthCards.Load(document.BigMonthCards);
        player.Hunts.Load(document.Hunts);
        player.PlayerLevelRewards.Load(document.PlayerLevelRewards);
        player.InteriorTasks.Load(document.InteriorTasks);
        player.Newbies.Load(document.Newbies);
        player.TaskActivities.Load(document.TaskActivities);
        player.Butlers.LoadProduction(document.ButlerProduction, uid => player.Characters.Get(uid)?.CharacterId, player.Assets.Items.Exists);
        player.IntelRisk.Load(document.IntelRisk);
        player.HorseRaces.Load(document.HorseRacing);

        player.DailyMissions.Load(
            document.DailyMissions?.DayAnchor ?? 0,
            document.DailyMissions?.Missions.Select(row =>
                new Managers.DailyMissionState(row.MissionId, row.Progress, row.Claimed)) ?? [],
            document.DailyMissions?.ClaimedRewards ?? []);

        player.Activities.Load(document.ActivityUnlocks);
        player.SignIn.Load(document.SignIn);

        player.BattlePasses.Load(
            document.BattlePasses?.Passes.Select(row =>
                (row.PassId, row.Level, row.Exp, row.AwardLevel)) ?? []);

        player.RegionProgress.Load(
            document.RegionProgress?.Subregions.Select(row =>
                (row.SubRegionId,
                    row.Sequences.Select(sequence => (sequence.SequenceId, sequence.Count)),
                    row.ClaimedValues.AsEnumerable())) ?? []);

        if (document.RegionProgress?.GatherCounts != true)
            player.RebuildGatherCounts();

        // Older saves did not record visits. Keep the regions of owned houses open, without announcing them.
        foreach (var house in player.Houses.Houses.Keys.Where(player.Houses.IsOwned))
            player.RegionProgress.Visit(player.Assets.Houses.Get(house)!.MapId);
        player.RegionProgress.DrainUnlocked();

        player.SilverCreatures.Load(
            document.SilverCreatures?.Creatures.Select(row =>
                new Managers.SilverCreatureState(row.UniqId, row.GrowthId, row.ItemId, row.Level)) ?? [],
            document.SilverCreatures?.InBattleUniqId ?? 0,
            document.SilverCreatures is { } creatures ?
                new SliverCreatureInstituteInfo {
                    Level = creatures.InstituteLevel, Exp = creatures.InstituteExp, ClaimedLevel = creatures.ClaimedLevel
                } :
                null, player.Guid);

        player.Buffs.Load(
            document.Buffs.Select(row => (row.BuffId, row.AttachUnix, row.LeftBattle)),
            player.UtcNow);

        player.RedPoints.Load(document.RedPoint?.Static ?? [], document.RedPoint?.Dynamic ?? [], document.RedPoint?.Acknowledged);

        player.MonthCards.LoadStates(document.MonthCards.Select(card => new MonthCardState(card.CardId,
            DateTimeOffset.FromUnixTimeSeconds(card.OverdueUnix), DateTimeOffset.FromUnixTimeSeconds(card.RewardUnix),
            card.LastNotice)));

        player.LoadChargePurchases(document.ChargePurchases);

        player.Dungeons.Load(
            document.Dungeons?.Finishes.Select(row => (row.DungeonId, row.Count)) ?? [],
            document.Dungeons?.Types.Select(row => (row.TypeId, row.UsedDay, row.UsedWeek, row.Anchor)) ?? [],
            document.Dungeons?.Hordes.Select(row => (row.HordeId, row.KillCount, row.StarAward)) ?? [],
            document.Dungeons?.Current is { } current ?
                new DungeonRun(current.DungeonId, current.BattleId,
                    current.PlayId, current.SelectDropId, current.ContinuousTimes, current.StaminaPaid, current.LastCompletedBattle) {
                    TrainingSettled = current.TrainingSettled
                } :
                null,
            document.Dungeons?.Selections ?? [], document.Dungeons?.UnlockedGroups ?? [],
            player.UtcNow, document.Dungeons?.LastHordeSettlement);
        player.Dungeons.LoadPendingRewards(document.Dungeons?.PendingRewards ?? [], player.UtcNow);
        player.DropOpenWorldRunOnLogin();
        player.LeaveStrandedDungeonMap();
        player.LeaveHouseInteriorOnLogin();

        player.Wanted.Load(
            document.Wanted.Select(row => (row.EntryId, row.Count)),
            FromWantedRunSave(document.WantedRun), document.WantedObtainedGems);
        player.Wanted.LoadProgress(document.WantedProgress);
        player.LeaveWantedMapOnLogin();

        player.Battles.LoadPatrolCooldowns(document.PatrolCooldowns
            .Select(row => (row.ClusterId, DateTimeOffset.FromUnixTimeSeconds(row.UntilUnix))));
        player.LoadTemporaryTeams(document.TemporarySelections, document.ActiveTemporaryTeam, document.SuspendedStoryTeam);
    }

    private static RoleSaveDocument.WantedRunSave? ToWantedRunSave(WantedRunSnapshot? run) =>
        run is null ?
            null :
            new RoleSaveDocument.WantedRunSave {
                Gems = run.Gems ?? new(),
                Effects = run.Effects ?? new(),
                Rewards = run.Rewards ?? new(),
                UnlimitedNum = run.UnlimitedNum,
                Suspended = run.Suspended,
                EntryId = run.EntryId,
                RouteId = run.RouteId,
                MaxStep = run.MaxStep,
                Step = run.Step,
                Current = new RoleSaveDocument.WantedStepSave {
                    Status = (int)run.Current.Status,
                    ProcessId = run.Current.ProcessId,
                    EventId = run.Current.EventId,
                    EventDone = run.Current.EventDone,
                    Recovered = run.Current.Recovered,
                    Awards = run.Current.Awards
                        .Select(award => new RoleSaveDocument.WantedStepAwardSave {
                            AwardId = award.AwardId,
                            Uid = award.Uid,
                            Type = award.Type,
                            Options = award.Options.ToList(),
                            Gems = award.Gems,
                            RefreshNum = award.RefreshNum,
                            Chosen = award.Chosen
                        })
                        .ToList()
                },
                History = run.History.ToList(),
                Blesses = run.Blesses.ToList(),
                Bionics = run.Bionics
                    .Select(bionics => new RoleSaveDocument.WantedBionicsSave {
                        EntryId = bionics.EntryId,
                        UniqId = bionics.UniqId
                    })
                    .ToList(),
                Relics = run.Relics.ToList(),
                Uid = run.Uid,
                NextEvents = run.NextEvents,
                RedeemedSteps = run.RedeemedSteps ?? [],
                CoinsTotal = run.CoinsTotal,
                CoinsCurrent = run.CoinsCurrent,
                ReviveCount = run.ReviveCount,
                ClearedAdventureBattlefield = run.ClearedAdventureBattlefield,
                ResetPoint = run.ResetPoint is { } point ?
                    new RoleSaveDocument.WantedResetPointSave {
                        Id = point.Id,
                        X = point.X,
                        Y = point.Y,
                        Z = point.Z
                    } :
                    null,
                Adventures = run.Adventures
                    .Select(adventure => new RoleSaveDocument.WantedAdventureSave {
                        AdventureId = adventure.AdventureId,
                        ContentId = adventure.ContentId,
                        DialogId = adventure.DialogId,
                        OptionResult = adventure.OptionResult
                    })
                    .ToList(),
                Shops = run.Shops
            };

    private static WantedRunSnapshot? FromWantedRunSave(RoleSaveDocument.WantedRunSave? run) =>
        run is null || run.Current is null ?
            null :
            new WantedRunSnapshot(
                run.EntryId,
                run.RouteId,
                run.MaxStep,
                run.Step,
                new WantedStepSnapshot(
                    (EnmWantedStepStatus)run.Current.Status,
                    run.Current.ProcessId,
                    run.Current.EventId,
                    run.Current.EventDone,
                    run.Current.Awards
                        .Select(award => new WantedStepAward(award.AwardId, award.Uid, award.Type, award.Options.ToList(), award.Chosen) { Gems = award.Gems, RefreshNum = award.RefreshNum })
                        .ToList()) { Recovered = run.Current.Recovered },
                run.History.ToList(),
                run.Blesses.ToList(),
                run.Bionics
                    .Select(bionics => new WantedBionics(bionics.EntryId, bionics.UniqId))
                    .ToList(),
                run.Relics.ToList(),
                run.CoinsTotal,
                run.ReviveCount,
                run.ResetPoint is { } point ? (point.Id, point.X, point.Y, point.Z) : null,
                run.Adventures
                    .Select(adventure => new WantedAdventure(
                        adventure.AdventureId, adventure.ContentId, adventure.DialogId, adventure.OptionResult))
                    .ToList(),
                run.Shops, run.Uid, run.NextEvents, run.RedeemedSteps, run.Suspended,
                run.Gems, run.UnlimitedNum, run.CoinsCurrent, run.Effects, run.Rewards) {
                ClearedAdventureBattlefield = run.ClearedAdventureBattlefield
            };

    private static TeamState ToTeamState(RoleSaveDocument.TeamSave team) => new() {
        TeamId = team.TeamId,
        Name = team.Name,
        Members = team.Members
            .Select(m => new TeamMemberState {
                Slot = m.Slot, InstId = m.InstId, CharacterId = 0, Gems = m.Gems, TemporaryLiquid = m.TemporaryLiquid
            })
            .ToList()
    };
}
