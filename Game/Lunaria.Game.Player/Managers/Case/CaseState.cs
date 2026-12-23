using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record CaseClueState(ulong Id, ulong GainTime, bool OnSlot, uint NodeId, bool Deduced)
{
    public ClueStatus ToProto() => new() { ClueId = Id, GainTime = GainTime, OnSlot = OnSlot, NodeId = NodeId, Deduced = Deduced };
}

public sealed record CaseState
{
    public uint CaseId { get; init; }
    public ImmutableArray<uint> Path { get; init; } = [];
    public ImmutableSortedDictionary<ulong, CaseClueState> Clues { get; init; } = ImmutableSortedDictionary<ulong, CaseClueState>.Empty;
    public ImmutableSortedSet<ulong> Evidence { get; init; } = [];
    public ImmutableSortedSet<ulong> DecryptedEvidence { get; init; } = [];
    public ImmutableSortedSet<uint> PublishedPhases { get; init; } = [];
    public ImmutableSortedSet<uint> EndingPhases { get; init; } = [];
    public ImmutableSortedSet<uint> VideoPlayedIds { get; init; } = [];
    public ImmutableSortedSet<uint> CompletedStages { get; init; } = [];
    public bool RewardClaimed { get; init; }
    public bool Hidden { get; init; }

    [JsonIgnore]
    public uint FinishedPhase => Path.LastOrDefault();

    public ProcessingCase ToProto() => new() {
        CaseId = CaseId, FinishedPhase = FinishedPhase, ClueStatus = { Clues.Values.Select(clue => clue.ToProto()) },
        EvidenceStatus = { Evidence.Select(id => new EvidenceStatus { EvidenceId = id, Decrypted = DecryptedEvidence.Contains(id) }) },
        PublishedPhases = { PublishedPhases }, EndingPhases = { EndingPhases }, VideoPlayedIds = { VideoPlayedIds }, RewardClaimed = RewardClaimed
    };
}
