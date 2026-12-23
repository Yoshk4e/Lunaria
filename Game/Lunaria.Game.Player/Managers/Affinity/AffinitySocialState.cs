using Lunaria.Game.Resources;

namespace Lunaria.Game.Player.Managers;

public sealed record AffinityInviteHistory(uint Location, uint Count, IReadOnlyList<uint> Scenarios);

public sealed record AffinitySocialState
{
    public uint ReadStage { get; init; }
    public IReadOnlyList<uint> ReadIntel { get; init; } = [];
    public IReadOnlyList<uint> ReadVoices { get; init; } = [];
    public IReadOnlyList<uint> ReadPhotos { get; init; } = [];
    public uint CoverPhoto { get; init; }
    public IReadOnlyList<AffinityInviteHistory> Invites { get; init; } = [];
    public IReadOnlyList<uint> AcceptedDates { get; init; } = [];
    public IReadOnlyList<uint> RewardedDates { get; init; } = [];
    public IReadOnlyList<uint> CompletedDateTasks { get; init; } = [];
}

public sealed record AffinityLetterState(uint Id, long QueuedAt)
{
    public long DeliveredAt { get; init; }
    public long ReadAt { get; init; }
    public long ReplyAt { get; init; }
    public uint OptionId { get; init; }
    public bool Rewarded { get; init; }
    public IReadOnlyList<ItemGrant> Committed { get; init; } = [];
}
