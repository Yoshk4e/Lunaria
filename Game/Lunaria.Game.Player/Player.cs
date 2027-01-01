using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Gameplay;
using Google.Protobuf;
using Lunaria.Common;
using Lunaria.Game.Battle;
using Lunaria.Game.Buff;
using Lunaria.Game.Characters;
using Lunaria.Game.Characters.Teams;
using Lunaria.Game.Collections;
using Lunaria.Game.Dungeons;
using Lunaria.Game.Gacha;
using Lunaria.Game.Guide;
using Lunaria.Game.Inventory;
using Lunaria.Game.Limits;
using Lunaria.Game.Mail;
using Lunaria.Game.Motives;
using Lunaria.Game.Equipment;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Progression;
using Lunaria.Game.Resources;
using Lunaria.Game.Shop;
using Lunaria.Game.Tasks;
using Lunaria.Game.Wanted;
using Lunaria.Game.Logging;
using Microsoft.Extensions.Logging;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

[TrackChildren]
public sealed partial class Player : TrackedObject
{
    private readonly GameData assets;
    private readonly OperationTimeProvider _time;
    internal Persistence.Saves.RoleSaveBaseline SaveBaseline { get; } = new();

    internal static class TrackingKeys
    {
        public const string RedeemedCodes = nameof(_redeemedCodes);
        public const string ReceivedSystemMails = nameof(_receivedSystemMails);
        public const string PendingRewardMail = nameof(_pendingRewardMail);
        public const string TemporarySelections = nameof(_temporarySelections);
        public const string BoughtMoneyPacks = nameof(_boughtMoneyPacks);
    }

    public Player(ulong sessionId, GameData assets, TimeProvider? timeProvider = null, GameplayRandom? random = null)
    {
        this.assets = assets;
        _time = timeProvider as OperationTimeProvider ?? new OperationTimeProvider(timeProvider ?? TimeProvider.System);
        RandomSources = random ?? new GameplayRandom();
        SessionId = sessionId;
        Map = new(assets);
        Expose = new(assets.Expose);
        Characters = new(assets);
        Teams = new(assets);
        TempTeams = new(assets);
        Skills = new(assets);
        Bag = new(assets, _time);
        Wallet = new(assets);
        Progress = new(assets);
        Guides = new(assets);
        GlobalEvents = new(assets.Unlocks);
        Limits = new(assets);
        Mails = new(assets);
        Shop = new(assets);
        Store = new(assets.Store);
        Motives = new(assets);
        Equipment = new(assets.Equipment, RandomSources.Equipment);
        Characters.Modifiers = BonusModifiers;
        Gacha = new(assets.Gacha);
        Tasks = new(assets);
        Collections = new(assets);
        Cases = new(assets);
        Achievements = new(assets.Achievements);
        Houses = new(assets);
        Profiles = new(assets.Profiles);
        Settings = new(assets.Settings);
        CharacterGuideBook = new(assets.Characters);
        Vehicles = new(assets.Vehicles);
        Butlers = new(assets.Butlers);
        Affinities = new(assets.Affinity);
        Memories = new(assets.Memories);
        Crafting = new(assets.Crafting);
        WindRoads = new(assets.WindRoads);
        Interactions = new(assets.Interactions);
        WorldSkills = new(assets.WorldSkills);
        LockPicking = new(assets.LockPicking);
        FollowRewards = new(assets.FollowRewards);
        SignGifts = new(assets.SignGifts);
        Newspapers = new(assets.Newspapers);
        Furniture = new(assets.Furniture);
        BlindBoxes = new(assets.BlindBoxes);
        Coffee = new(assets.Coffee);
        Balatro = new(assets.Balatro, id => assets.Balatro.JokerUnlocked(id, item => Bag.CountOf(item) > 0));
        Abyss = new(assets.Abyss);
        BattleData = new(assets.BattleData,
            () => checked((ulong)(Roles.Active() ?? throw new InvalidOperationException("Battle data requires an active role.")).Id),
            WorldId);
        Blackboards = new(assets.Blackboards);
        FriendDiscovery = new(assets.Friends, TimeSpan.FromMilliseconds(assets.Policy.FriendDiscovery.SearchCooldownMilliseconds));
        ChallengeStages = new(assets.ChallengeStages);
        MultiRewards = new(assets.MultiRewards);
        BigMonthCards = new(assets.BigMonthCards);
        Hunts = new(assets.Hunts);
        PlayerLevelRewards = new(assets.PlayerLevelRewards);
        InteriorTasks = new(assets.InteriorTasks);
        Newbies = new(assets.Newbies);
        TaskActivities = new(assets.TaskActivities);

        Houses.InteriorResidents = house => new HouseInteriorResidentInfo {
            HouseId = house, ResidentCharUid = { Butlers.Residents(house).Characters },
            HousekeeperCharUid = Butlers.Residents(house).Housekeeper
        };
        IntelRisk = new(assets.HouseDispatch);
        HorseRaces = new(assets.HorseRacing);

        Houses.Character = id =>
            Characters.Get(id) is {} character && assets.Characters.Get(character.CharacterId) is {} row ?
                new HouseCharacter(character.CharacterId, character.Level, row.Identity, row.Element) :
                null;
        DailyMissions = new(assets.DailyMissions, _time);
        Activities = new(assets.Activities);
        SignIn = new(assets.SignIn);
        BattlePasses = new(assets, _time);
        RegionProgress = new(assets);
        SilverCreatures = new(assets);
        Buffs = new(assets);
        MonthCards = new(assets);
        Dungeons = new(assets, Guid);

        Dungeons.ExtraWeeklyAttempts = type => Butlers.Effects(Houses.IsOwned)
            .Where(row => row.SkillEffectType == Resources.Tables.ButlerSkillEffect.WeeklyDungeon &&
                          assets.Butlers.DungeonRule(row).DungeonTypes.Contains(type))
            .Select(row => assets.Butlers.DungeonRule(row).Count).DefaultIfEmpty().Max();

        Butlers.WeeklySpent = (type, now) => {
            var used = Dungeons.UsedAttempts(type, now).UsedWeek;
            var limit = assets.Dungeons.TypeInstance(type)?.LimitParam ?? 0;
            return used - Math.Min(used, limit);
        };
        Wanted = new(assets, Guid, RandomSources.Wanted);
        Cooldowns = new(_time);
        CurrentWeather = (WeatherType)assets.Starter.Weather;
        GameTimeMinutes = assets.Starter.GameTime;
        ConnectTrackedChildren();
        Changes.PreserveLoadedChanges = () => HasActiveRole;
        Changes.AcceptAll();
    }

    // Log gameplay events at trace level and outcomes at info level.
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Player");

    /// <summary>Session ID used by SCAccountLogin.connect_identify_id and SCSchemaInfoSync.login_id.</summary>
    public ulong SessionId { get; }
    public uint WorldId => 1;

    [Untracked]
    public LoadingState LoadingState { get; set; } = LoadingState.Pending;

    /// <summary>All player systems share one instance ID sequence.</summary>
    public GuidManager Guid { get; } = new();

    public AccountManager Account { get; } = new();
    public RoleManager Roles { get; } = new();
    public MapManager Map { get; }
    public ExposeManager Expose { get; }
    public CraftingManager Crafting { get; }
    public WindRoadManager WindRoads { get; }
    public InteractionManager Interactions { get; }
    public WorldSkillManager WorldSkills { get; }
    public LockPickingManager LockPicking { get; }
    public FollowRewardManager FollowRewards { get; }
    public SignGiftManager SignGifts { get; }
    public NewspaperManager Newspapers { get; }
    public FurnitureManager Furniture { get; }
    public BlindBoxManager BlindBoxes { get; }
    public CoffeeManager Coffee { get; }
    public BalatroManager Balatro { get; }
    public AbyssManager Abyss { get; }
    public BattleDataManager BattleData { get; }
    public BlackboardManager Blackboards { get; }
    public FriendDiscoveryManager FriendDiscovery { get; }
    public ChallengeStageManager ChallengeStages { get; }
    public MultiRewardManager MultiRewards { get; }
    public BigMonthCardManager BigMonthCards { get; }
    public HuntManager Hunts { get; }
    public PlayerLevelRewardManager PlayerLevelRewards { get; }
    public InteriorTaskManager InteriorTasks { get; }
    public NewbieManager Newbies { get; }
    public TaskActivityManager TaskActivities { get; }
    public CharacterManager Characters { get; }
    public TeamManager Teams { get; }

    public TempTeamManager TempTeams { get; }
    public SkillManager Skills { get; }
    internal ItemBagManager Bag { get; }

    internal ItemCooldownManager Cooldowns { get; }
    internal WalletManager Wallet { get; }
    public ProgressManager Progress { get; }
    public IntelRiskManager IntelRisk { get; }
    public AffinityManager Affinities { get; }
    public MemoryManager Memories { get; }
    public HorseRaceManager HorseRaces { get; }

    public GuideManager Guides { get; }
    public GlobalEventManager GlobalEvents { get; }

    public LimitGroupManager Limits { get; }

    public MailManager Mails { get; }

    public ShopManager Shop { get; }

    public StoreManager Store { get; }

    internal MotiveManager Motives { get; }
    internal EquipmentManager Equipment { get; }

    public GachaManager Gacha { get; }

    public TaskManager Tasks { get; }

    [Untracked]
    public bool TasksBootstrapped { get; set; }

    public CollectionManager Collections { get; }

    public CaseManager Cases { get; }

    public AchievementManager Achievements { get; }

    public HouseManager Houses { get; }
    public ProfileManager Profiles { get; }
    public SettingManager Settings { get; }
    public CharacterGuideBookManager CharacterGuideBook { get; }
    public VehicleManager Vehicles { get; }
    public ButlerManager Butlers { get; }

    public DailyMissionManager DailyMissions { get; }

    public SignInManager SignIn { get; }
    public ActivityManager Activities { get; }

    public BattlePassManager BattlePasses { get; }

    public RegionProgressManager RegionProgress { get; }

    public SilverCreatureManager SilverCreatures { get; }

    public BuffManager Buffs { get; }

    public RedPointManager RedPoints { get; } = new();

    public MonthCardManager MonthCards { get; }

    /// <summary>Battle state lasts only for the current login session.</summary>
    internal BattleManager Battles { get; } = new();

    public DungeonManager Dungeons { get; }

    public WantedManager Wanted { get; }

    public GameplayRandom RandomSources { get; }
    public TimeProvider Time => _time;
    public DateTimeOffset UtcNow => _time.GetUtcNow();
    public IDisposable BeginOperation(DateTimeOffset? now = null) => _time.Begin(now);

    public GameData Assets => assets;

    public bool IsLoggedIn => Account.IsBound;

    public bool SaveDirty => Changes.HasChanges;

    /// <summary>Accept all current changes. Saves should accept their captured batch after commit.</summary>
    public void ClearSaveDirty() => Changes.AcceptAll();

    public RoleInfo RoleInfo(RoleState role) => new() {
        BaseInfo = new RoleBaseInfo {
            RoleId = (ulong)role.Id,
            RoleName = ByteStringUtf8(role.Name),
            Gender = (EnmGender)role.Gender,
            RoleNameInited = role.Initialized,
            NameCode = role.NameCode,
            NextRenameTime = role.NextRenameTime,
            NextSecondRenameTime = role.NextSecondRenameTime,
            PlayerAttr = { PlayerAttrs() },
            LevelData = LevelData(),
            Money = { Wallet.MoneyData() },
            SecondRoleName = ByteStringUtf8(role.SecondName)
        },
        MapInfo = new RoleMapInfo {
            CurrentGametime = GameTimeMinutes,
            CurrentWeather = (uint)CurrentWeather
        },
        GlobalConf = assets.GlobalConfig.GlobalConf
    };

    /// <summary>The client reads meters and coin from player_attr as well as money.</summary>
    private IEnumerable<PlayerAttr> PlayerAttrs()
    {
        yield return IntAttr(PlayerAttrType.EnmPlayerAttrCoin, (int)Math.Min(Wallet.Coin, int.MaxValue));
        yield return IntAttr(PlayerAttrType.EnmPlayerAttrSatiety, Progress.Satiety);
        yield return IntAttr(PlayerAttrType.EnmPlayerAttrStaminaCur, Progress.Stamina);
        yield return StaminaFullTimeAttr();
    }

    /// <summary>Unix milliseconds at which natural regeneration fills the stamina meter.</summary>
    internal PlayerAttr StaminaFullTimeAttr() => new() {
        AttrType = (int)PlayerAttrType.EnmPlayerAttrStaminaFulltime,
        ValueUint64 = (ulong)Progress.StaminaFullTime(UtcNow).ToUnixTimeMilliseconds()
    };

    private static PlayerAttr IntAttr(PlayerAttrType attrType, int value) => new() {
        AttrType = (int)attrType,
        ValueInt32 = value
    };

    private static ByteString ByteStringUtf8(string s) =>
        ByteString.CopyFromUtf8(s);
}
