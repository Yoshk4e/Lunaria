using System.Text.Json;
using System.Text.Json.Serialization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>Server-defined rules for gaps in the recovered tables.</summary>
public sealed record GameplayPolicy
{
    public string Provenance { get; init; } = "";
    public WantedPolicy Wanted { get; init; } = new();
    public DungeonPolicy Dungeons { get; init; } = new();
    public BattleReportPolicy BattleReports { get; init; } = new();
    public FriendDiscoveryPolicy FriendDiscovery { get; init; } = new();
    public List<ScheduledAnnouncement> Announcements { get; init; } = [];
    public HashSet<uint> DisabledMonthCards { get; init; } = [];
    public HashSet<SystemFunction> DisabledSystems { get; init; } = [];
    public uint StarterVehicleId { get; init; }
    public AffinityGiftPolicy AffinityGifts { get; init; } = new();
    // First-open XP for pin-consuming locks with empty native reward rows.
    public Dictionary<LockDifficulty, uint> LockPickingExperience { get; init; } = [];
    public bool FundFullLockPickingTree { get; init; }
    // How goods sold for real money are paid for. Free ignores the bind-diamond prices below.
    public ChargeCheckout ChargeCheckout { get; init; } = ChargeCheckout.BindDiamond;
    // Local checkout preserves the previous bind-diamond price; this is not a fiat price tier.
    public uint MonthCardBindDiamondPrice { get; init; } = 300;
    // Empty keeps paid battle-pass offers unavailable until local prepaid prices are chosen.
    public Dictionary<uint, uint> BigMonthCardBindDiamondPrices { get; init; } = [];
    // Local checkout prices for sign-in gifts, keyed by charge ID. Unlisted gifts cannot be bought.
    public Dictionary<uint, uint> SignGiftBindDiamondPrices { get; init; } = [];
    // Local checkout prices for store gifts sold for real money, keyed by charge ID. Unlisted gifts cannot be bought.
    public Dictionary<uint, uint> StoreGiftBindDiamondPrices { get; init; } = [];
    // Permanent task activities lack native start times; reset anchors are explicit server policy.
    public Dictionary<uint, DateTimeOffset> TaskActivityStarts { get; init; } = [];
    // Fallback schedules keyed by the missing P_RefreshConfigTable ID.
    public Dictionary<uint, LimitRefreshSchedule> LimitRefreshSchedules { get; init; } = [];
    public Dictionary<uint, uint> SkillCostItemOverrides { get; init; } = [];
    /// <summary>
    /// Automatic task starts suppressed by server policy, keyed by task type.
    /// </summary>
    public Dictionary<uint, uint[]> UnseededTasks { get; init; } = [];

    public static GameplayPolicy Load(string path)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter());
        GameplayPolicy policy;

        try
        {
            policy = JsonSerializer.Deserialize<GameplayPolicy>(File.ReadAllText(path), options) ?? throw new JsonException("null policy");
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            throw new ResourceException(path, $"cannot load gameplay policy: {ex.Message}");
        }

        if (policy.Announcements is null)
            throw new ResourceException(path, "announcements must be a list");

        var announcementIds = new HashSet<uint>();
        foreach (var announcement in policy.Announcements)
        {
            if (announcement is null || !announcement.IsValid())
                throw new ResourceException(path, $"invalid announcement {announcement?.Id}");
            if (!announcementIds.Add(announcement.Id))
                throw new ResourceException(path, $"duplicate announcement ID {announcement.Id}");
        }

        if (policy.DisabledSystems is null)
            throw new ResourceException(path, "disabledSystems must be a list");

        if (policy.AffinityGifts is null)
            throw new ResourceException(path, "affinityGifts must be an object");

        if (policy.LockPickingExperience is null || policy.LockPickingExperience.Any(pair =>
                !Enum.IsDefined(pair.Key) || pair.Key == LockDifficulty.Free || pair.Value == 0))
            throw new ResourceException(path, "invalid lockpicking experience rules");

        if (policy.LimitRefreshSchedules is null || policy.LimitRefreshSchedules.Any(pair =>
                pair.Key == 0 || !Enum.IsDefined(pair.Value)))
            throw new ResourceException(path, "invalid limit refresh schedules");

        if (policy.FriendDiscovery is null || policy.FriendDiscovery.SearchCooldownMilliseconds <= 0 ||
            policy.FriendDiscovery.RecommendationCandidateLimit <= 0)
            throw new ResourceException(path, "invalid friend discovery resource limits");

        if (policy.BattleReports.MaxEvents <= 0 || policy.BattleReports.MaxActors <= 0 || policy.BattleReports.MaxAttributesPerActor <= 0
            || policy.BattleReports.MaxEventBytes <= 0 || policy.BattleReports.MaxReportBytes is <= 0 or > BattleDataAssets.MaxResponseBytes)
            throw new ResourceException(path, "invalid battle-report resource limits");

        if (policy.Dungeons.PendingRewardLifetimeSeconds == 0
            || policy.Wanted.SelectOptions is < 1 or > 16 || policy.Wanted.DefaultCandidateWeight == 0
            || policy.Wanted.AdventureFailureChancePercent > 100
            || policy.Wanted.AdventureEffectAwards is null
            || policy.Wanted.Gems.BoostChancePercent > 100 || policy.Wanted.Gems.BoostLevels < 2
            || policy.Wanted.Gems.ReshapeFromStep == 0 || policy.Wanted.Gems.TransformationsPerRoom == 0)
            throw new ResourceException(path, "invalid interval, cap or selection size");

        return policy;
    }
}

public enum ChargeCheckout
{
    BindDiamond,
    Free
}

public enum LimitRefreshSchedule
{
    Daily = RefreshPeriod.Daily,
    Weekly = RefreshPeriod.Weekly
}

/// <summary>Local request limits where no native server policy was exported.</summary>
public sealed record FriendDiscoveryPolicy
{
    public int SearchCooldownMilliseconds { get; init; } = 1000;
    public int RecommendationCandidateLimit { get; init; } = 500;
}

/// <summary>Local ingestion resource limits, independent of combat-rule validation.</summary>
public sealed record BattleReportPolicy
{
    public int MaxEvents { get; init; } = 2048;
    public int MaxActors { get; init; } = 512;
    public int MaxAttributesPerActor { get; init; } = 256;
    public int MaxEventBytes { get; init; } = 8192;
    public int MaxReportBytes { get; init; } = BattleDataAssets.MaxResponseBytes;
}

public sealed record DungeonPolicy
{
    // C_ClientGlobalConfig.RewardExpireInterval, in seconds.
    public uint PendingRewardLifetimeSeconds { get; init; } = 300;
}

public sealed record WantedPolicy
{
    public uint AdventureFailureChancePercent { get; init; }
    // Maps native adventure effect IDs to local award definitions where the outcome was recovered.
    public Dictionary<uint, uint> AdventureEffectAwards { get; init; } = [];
    public WantedGemPolicy Gems { get; init; } = new();
    public int SelectOptions { get; init; } = 3;
    public uint DefaultCandidateWeight { get; init; } = 100;
    public bool RedeemOncePerCompletedStep { get; init; } = true;
    public uint AwardRefreshCost { get; init; }

    /// <summary>Rows of P_WantedPosterBlessTable the released client has no effect, card or localized text for.</summary>
    public HashSet<uint> UnreleasedBlesses { get; init; } = [];
}

/// <summary>Inferred balance for the unrecovered S_WPGemBonus rules.</summary>
public sealed record WantedGemPolicy
{
    public uint BoostChancePercent { get; init; } = 10;
    public uint BoostLevels { get; init; } = 2;
    public uint ReshapeFromStep { get; init; } = 5;
    public uint TransformationsPerRoom { get; init; } = 1;
}

public enum WantedCurrencySource
{
    Run,
    Item
}

public sealed record WantedAwardRule
{
    public int MinCount { get; init; } = 1;
    public int MaxCount { get; init; } = 1;
    public uint[] Qualities { get; init; } = [];
    public uint[] Candidates { get; init; } = [];
    public uint[] Excluded { get; init; } = [];
    public WantedCurrencySource Currency { get; init; }
    public uint CurrencyItemId { get; init; }
    public uint Amount { get; init; }
    public Dictionary<uint, uint> Weights { get; init; } = [];
}
