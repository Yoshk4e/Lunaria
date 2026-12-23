using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Player.Managers;

public sealed record AffinityCharacterState(ulong Uid, uint Level = 1, uint Exp = 0)
{
    public uint ClaimedLevel { get; init; }
    public uint AssistantPos { get; init; }
    public AffinityVisitState Visits { get; init; } = new();
    public AffinitySocialState Social { get; init; } = new();
    public uint TotalGifts { get; init; }
    public uint DailyGifts { get; init; }
    public uint DailyTotalGifts { get; init; }
    public uint ExtraGifts { get; init; }
    public ulong ReturnMilestones { get; init; }
    public ulong EfficiencyMilestones { get; init; }
}

public sealed record AffinityTaskQuota(uint CharacterId, uint Count);

public sealed record AffinitySave
{
    public long Day { get; init; }
    public uint DailyGifts { get; init; }
    public IReadOnlyList<AffinityCharacterState> Characters { get; init; } = [];
    public IReadOnlyList<AffinityTaskQuota> TaskQuotas { get; init; } = [];
    public IReadOnlyList<uint> DailyAssistantPositions { get; init; } = [];
    public IReadOnlyList<uint> VisitedAssistantPositions { get; init; } = [];
    public long LastOfficeInviteDay { get; init; }
    public uint OfficeInviteStreak { get; init; }
    public uint BestOfficeInviteStreak { get; init; }
    public uint DailyInvites { get; init; }
    public IReadOnlyList<AffinityLetterState> Letters { get; init; } = [];
    public bool HasOpenedLetterPage { get; init; }
}

public sealed partial class AffinityManager(AffinityAssets assets) : TrackedObject
{
    private AffinitySave __tracked_state = new();
    [Tracked] private partial AffinitySave _state { get; set; }
    public AffinitySave Save => _state;
    public AffinityCharacterState Get(ulong uid) => _state.Characters.FirstOrDefault(row => row.Uid == uid) ?? new(uid);
    public uint Level(ulong uid) => Get(uid).Level;
    public uint RemainingGifts => assets.Setting(AffinityConstant.MaxGiftLimitAllCharacter) - _state.DailyGifts;
    public uint RegularRemaining(ulong uid) => assets.Setting(AffinityConstant.MaxGiftLimitPerCharacter) - Get(uid).DailyGifts;
    public uint TaskQuota(uint character) => _state.TaskQuotas.FirstOrDefault(row => row.CharacterId == character)?.Count ?? 0;

    public bool AdvanceDay(DateTimeOffset now)
    {
        var day = GameDay.Start(now).ToUnixTimeSeconds();
        if (day <= _state.Day) return false;

        _state = _state with {
            Day = day,
            DailyGifts = 0,
            DailyInvites = 0,
            DailyAssistantPositions = [],
            Characters = _state.Characters.Select(row => row with {
                DailyGifts = 0,
                DailyTotalGifts = 0,
                ExtraGifts = 0,
                Visits = row.Visits with { DailyEventExp = 0, DailyEvents = [] }
            }).ToArray()
        };
        return true;
    }

    private static AffinitySave Replace(AffinitySave state, AffinityCharacterState character) => state with {
        Characters = state.Characters.Where(row => row.Uid != character.Uid).Append(character).OrderBy(row => row.Uid).ToArray()
    };

    private AffinityCharacterState Gain(AffinityCharacterState state, uint character, ulong amount, Func<uint, bool> taskFinished)
    {
        var exp = checked(state.Exp + amount);
        var level = state.Level;

        while (assets.Level(character, level) is { Exp: > 0 } current && exp >= current.Exp
                                                                      && assets.Level(character, level + 1) is {} next &&
                                                                      (next.BreakTaskId == 0 || taskFinished(next.BreakTaskId)))
        {
            exp -= current.Exp;
            level++;
        }
        var cap = assets.Level(character, level)?.Exp ?? 0;
        return state with { Level = level, Exp = checked((uint)Math.Min(exp, cap)) };
    }

    public AffinityCharacterState Gain(ulong uid, uint character, ulong amount, Func<uint, bool> taskFinished)
    {
        var state = Gain(Get(uid), character, amount, taskFinished);
        _state = Replace(_state, state);
        return state;
    }

    public void GrantTaskQuota(uint character, uint count)
    {
        if (assets.Level(character, 1) is null || count == 0) throw new ArgumentException("Invalid affinity task quota");

        var quota = checked(TaskQuota(character) + count);

        _state = _state with {
            TaskQuotas = _state.TaskQuotas.Where(row => row.CharacterId != character)
                .Append(new(character, quota)).OrderBy(row => row.CharacterId).ToArray()
        };
    }

    public void ClaimLevels(ulong uid) => _state = Replace(_state, Get(uid) with { ClaimedLevel = Get(uid).Level });

    public void Load(AffinitySave state, Func<ulong, uint?> character)
    {
        if (state.Day < 0 || state.DailyGifts > assets.Setting(AffinityConstant.MaxGiftLimitAllCharacter)
                          || state.Characters.Select(row => row.Uid).Distinct().Count() != state.Characters.Count
                          || state.Characters.Any(row => character(row.Uid) is not {} id || assets.Level(id, row.Level) is not {} level
                                                                                         || row.Exp > level.Exp ||
                                                                                         row.ClaimedLevel > row.Level ||
                                                                                         row.DailyGifts >
                                                                                         assets.Setting(AffinityConstant
                                                                                             .MaxGiftLimitPerCharacter)
                                                                                         || row.DailyTotalGifts > row.TotalGifts ||
                                                                                         row.DailyGifts > row.DailyTotalGifts
                                                                                         || row.ReturnMilestones >
                                                                                         assets.TotalExp(id, row.Level, row.Exp) /
                                                                                         assets.Setting(AffinityConstant
                                                                                             .ReturnGiftAffinityThreshold)
                                                                                         || row.EfficiencyMilestones >
                                                                                         assets.TotalExp(id, row.Level, row.Exp) /
                                                                                         assets.Setting(AffinityConstant
                                                                                             .EfficiencyUpAffinityThreshold)
                                                                                         || row.ExtraGifts > row.EfficiencyMilestones *
                                                                                         assets.Setting(AffinityConstant
                                                                                             .EfficiencyExtraGiftCount))
                          || state.TaskQuotas.Select(row => row.CharacterId).Distinct().Count() != state.TaskQuotas.Count
                          || state.TaskQuotas.Any(row => assets.Level(row.CharacterId, 1) is null || row.Count == 0))
            throw new InvalidDataException("Invalid saved affinity progression");

        var assistants = state.Characters.Where(row => row.AssistantPos != 0).ToArray();

        if (assistants.Any(row => !assets.IsAssistantPosition(row.AssistantPos))
            || assistants.Select(row => row.AssistantPos).Distinct().Count() != assistants.Length)
            throw new InvalidDataException("Invalid saved affinity assistant positions");

        ValidateVisits(state, character);
        ValidateSocial(state, character);
        _state = state;
        AcceptLoadedState();
    }
}
