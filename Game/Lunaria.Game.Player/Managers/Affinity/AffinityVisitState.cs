using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed record AffinityEventUsage(AffinityEventType Event, uint Count);
public sealed record AffinityEventRequest(ulong Uid, uint CharacterId, AffinityEventType Type, uint Parameter, DateTimeOffset Now);

public sealed record AffinityMemory(uint Id, AffinityEventType Event, uint Parameter, long CreatedAt, uint CompanionDays)
{
    public bool IsRead { get; init; }
    public bool IsFavorite { get; init; }
}

public sealed record AffinityVisitState
{
    public long MeetTimestamp { get; init; }
    public uint CompanionDays { get; init; }
    public ulong CompanionSeconds { get; init; }
    public uint DailyEventExp { get; init; }
    public uint TotalCoupleActions { get; init; }
    public IReadOnlyList<AffinityEventUsage> DailyEvents { get; init; } = [];
    public IReadOnlyList<AffinityEventUsage> LifetimeEvents { get; init; } = [];
    public IReadOnlyList<uint> CompletedActions { get; init; } = [];
    public IReadOnlyList<uint> Photos { get; init; } = [];
    public IReadOnlyList<AffinityMemory> Memories { get; init; } = [];
}
