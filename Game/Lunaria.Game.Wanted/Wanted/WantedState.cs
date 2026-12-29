using Msg;

namespace Lunaria.Game.Wanted;

public sealed record WantedBionics(uint EntryId, ulong UniqId);

public sealed record WantedGemOffer(uint Id, uint Level, bool Boosted, uint BonusLevel)
{
    public uint FinalLevel => Boosted ? BonusLevel : Level;
    public WantedResultGem ToProto() => new() { GemId = Id, Level = Level, TriggeredBonus = Boosted, BonusLevel = BonusLevel };
}

public sealed record WantedGemChange(WantedGemOffer Result, bool Transformation);
public sealed record WantedRunRewards(uint PassId = 0, uint Experience = 0, uint TalentPoints = 0)
{
    public IReadOnlyList<uint> AdventureAwards { get; init; } = [];
}

public sealed record WantedEffectRun
{
    public IReadOnlyList<uint> Nodes { get; init; } = [];
    public IReadOnlyDictionary<uint, uint> Executions { get; init; } = new Dictionary<uint, uint>();
    public IReadOnlyDictionary<uint, ulong> SpendAnchors { get; init; } = new Dictionary<uint, ulong>();
    public ulong Spent { get; init; }
    public IReadOnlyList<WantedStepAward> PendingAwards { get; init; } = [];
}

public sealed record WantedGemRun
{
    public IReadOnlyDictionary<uint, uint> Inventory { get; init; } = new Dictionary<uint, uint>();
    public IReadOnlyList<uint> Maxed { get; init; } = [];
    public uint CreditedKindCount { get; init; }
    public IReadOnlyList<uint> Characters { get; init; } = [];
    public bool AutoEquipOff { get; init; }
    public bool BoostUsed { get; init; }
    public uint Transformations { get; init; }
}

public sealed record WantedStepAward(uint AwardId, ulong Uid, uint Type, IReadOnlyList<uint> Options, bool Chosen)
{
    public IReadOnlyList<WantedGemOffer> Gems { get; init; } = [];
    public uint RefreshNum { get; init; }
}

public sealed record WantedStepState(
    uint Step,
    EnmWantedStepStatus Status,
    uint ProcessId,
    uint EventId,
    bool EventDone,
    IReadOnlyList<WantedStepAward> Awards
)
{
    public bool Recovered { get; init; }
}

public sealed record WantedAdventure(uint AdventureId, uint ContentId, uint DialogId, int OptionResult);
public sealed record WantedShopState(uint Id, IReadOnlyList<uint> Stock, IReadOnlyDictionary<uint, uint> Purchases);

public sealed record WantedStepSnapshot(
    EnmWantedStepStatus Status,
    uint ProcessId,
    uint EventId,
    bool EventDone,
    IReadOnlyList<WantedStepAward> Awards
)
{
    public bool Recovered { get; init; }
}

public sealed record WantedRunSnapshot(
    uint EntryId,
    uint RouteId,
    uint MaxStep,
    uint Step,
    WantedStepSnapshot Current,
    IReadOnlyList<uint> History,
    IReadOnlyList<uint> Blesses,
    IReadOnlyList<WantedBionics> Bionics,
    IReadOnlyList<uint> Relics,
    uint CoinsTotal,
    uint ReviveCount,
    (uint Id, int X, int Y, int Z)? ResetPoint,
    IReadOnlyList<WantedAdventure> Adventures,
    IReadOnlyList<WantedShopState> Shops,
    ulong Uid,
    IReadOnlyList<uint> NextEvents,
    IReadOnlyList<uint>? RedeemedSteps = null,
    bool Suspended = false,
    WantedGemRun? Gems = null,
    uint UnlimitedNum = 0,
    uint CoinsCurrent = 0,
    WantedEffectRun? Effects = null,
    WantedRunRewards? Rewards = null
)
{
    public uint ClearedAdventureBattlefield { get; init; }
}
