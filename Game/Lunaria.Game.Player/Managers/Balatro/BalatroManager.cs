using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BalatroSave
{
    public BalatroRunState? Run { get; init; }
    public uint LastWonRound { get; init; }
    public uint TotalRefreshes { get; init; }
    public bool NormalCleared { get; init; }
    public bool FirstPlayShopPending { get; init; }
    public long AppliedBlindGoldDelta { get; init; }
    public ulong TotalGoldGained { get; init; }
    public IReadOnlyList<uint> PassedLevels { get; init; } = [];
    public IReadOnlyList<uint> VisitedRounds { get; init; } = [];
}

public sealed partial class BalatroManager(BalatroAssets assets, Func<uint, bool> jokerUnlocked) : TrackedObject
{
    private const EnmBalatroRunStatus Playing = EnmBalatroRunStatus.BalatroRunStatusPlaying;
    private const EnmBalatroRunStatus Win = EnmBalatroRunStatus.BalatroRunStatusWin;
    private const EnmBalatroRunStatus Lose = EnmBalatroRunStatus.BalatroRunStatusLose;
    private const EnmBalatroRunStatus Gateway = EnmBalatroRunStatus.BalatroRunStatusHellGateway;
    private const EnmBalatroBlindStatus Ready = EnmBalatroBlindStatus.BalatroBlindStatusReady;
    private const EnmBalatroBlindStatus BlindPlaying = EnmBalatroBlindStatus.BalatroBlindStatusPlaying;
    private const EnmBalatroBlindStatus Shopping = EnmBalatroBlindStatus.BalatroBlindStatusShopping;
    private BalatroSave __tracked_state = new();
    [Tracked] private partial BalatroSave _state { get; set; }
    public BalatroSave Save => _state;
    public BalatroRunInfo? Run => _state.Run?.ToProto();
    public bool IsWin => Run is {} run && ((EnmBalatroRunStatus)run.RunStatus is Win or Gateway || _state.NormalCleared);
    public bool FirstClear => Run is {} run && IsWin && !_state.PassedLevels.Contains(run.LevelId);
    public uint ReplayLimit => RewardRound?.RepeatedDropNum ?? 0;
    public PBalatroPVEFieldTable? RewardRound =>
        Run is {} run && _state.LastWonRound != 0 ? assets.Round(run.LevelId, _state.LastWonRound) : null;
    private void Store(BalatroRunInfo run) => _state = _state with { Run = BalatroRunState.FromProto(run) };

    public SCBalatroQueryRsp Query(uint intel) => new() {
        HasRun = Run is not null, RunInfo = Run,
        PassLevels = { _state.PassedLevels }, UnlockedCharacterIds = { assets.UnlockedCharacters(intel, _state.PassedLevels) }
    };

    public int CheckStart(uint level, uint intel)
    {
        if (Run is not null) return (int)EnmTextCode.EnmTextBalatroRunAlreadyActive;
        if (assets.Level(level) is not {} row) return (int)EnmTextCode.EnmTextBalatroInvalidLevel;

        var character = assets.Character(row.CharacterId)!;
        if (!character.IsOpen) return (int)EnmTextCode.EnmTextBalatroCharacterNotOpen;

        if (!assets.UnlockedCharacters(intel, _state.PassedLevels).Contains(row.CharacterId))
            return (int)EnmTextCode.EnmTextBalatroCharacterNotUnlocked;
        if (intel < row.IntelCenterLevel) return (int)EnmTextCode.EnmTextBalatroIntelLevelNotEnough;

        return row.UnlockId != 0 && !_state.PassedLevels.Contains(row.UnlockId) ? (int)EnmTextCode.EnmTextBalatroPrevLevelNotPassed : 0;
    }

    public BalatroRunInfo Start(uint level, ulong uid, uint seed)
    {
        var run = new BalatroRunInfo {
            RunUid = uid, Seed = seed, LevelId = level, RoundIndex = 1,
            RunStatus = (uint)Playing, BlindStatus = (uint)Ready, Gold = checked((int)assets.InitialGold)
        };

        _state = _state with {
            LastWonRound = 0, TotalRefreshes = 0, NormalCleared = false, AppliedBlindGoldDelta = 0, TotalGoldGained = assets.InitialGold
        };
        VisitRound(run);
        Store(run);
        return run;
    }

    private void VisitRound(BalatroRunInfo run)
    {
        var round = assets.Round(run.LevelId, run.RoundIndex);
        run.IsFirstPlay = round is not null && !_state.VisitedRounds.Contains(round.Id);
        if (run.IsFirstPlay) _state = _state with { VisitedRounds = _state.VisitedRounds.Append(round!.Id).Order().ToArray() };
    }

    public int CheckSettlement(CSBalatroEndReq request)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if (!Enum.IsDefined(request.FailReason)) return (int)EnmTextCode.EnmTextInvalidArgs;

        if ((EnmBalatroRunStatus)run.RunStatus == Playing && request.FailReason != EnmBalatroFailReason.BalatroFailReasonGiveUp)
            return (int)EnmTextCode.EnmTextBalatroRunNotOver;
        if (request.RepeatedClaimCount > ReplayLimit) return (int)EnmTextCode.EnmTextBalatroRepeatedClaimExceed;

        return ValidSettlementRecords(request, run) ? 0 : (int)EnmTextCode.EnmTextInvalidArgs;
    }

    public void Settle()
    {
        var passed = FirstClear ? _state.PassedLevels.Append(Run!.LevelId).Order().ToArray() : _state.PassedLevels;

        _state = _state with {
            Run = null,
            LastWonRound = 0,
            TotalRefreshes = 0,
            NormalCleared = false,
            FirstPlayShopPending = false,
            AppliedBlindGoldDelta = 0,
            TotalGoldGained = 0,
            PassedLevels = passed
        };
    }

    public void Load(BalatroSave state)
    {
        if (state.PassedLevels.Count > (int)EnmSizeLimit.MaxBalatroLevelLen || state.PassedLevels.Distinct().Count() !=
                                                                            state.PassedLevels.Count
                                                                            || state.PassedLevels.Any(id => assets.Level(id) is null) ||
                                                                            state.VisitedRounds.Distinct().Count() != state.VisitedRounds.Count
                                                                            || state.VisitedRounds.Any(id => !assets.HasRoundId(id)))
            throw new InvalidDataException("Invalid saved Scarlet Gambit history");

        if (state.FirstPlayShopPending && state.Run?.Status != Gateway)
            throw new InvalidDataException("Saved Scarlet Gambit shop pending outside the nightmare gateway");

        if (state.Run is not null)
        {
            var run = state.Run.ToProto();
            var completed = state.Run.Status is Win or Gateway;

            // Older saves point a won run at the round after the last one won.
            if (completed && state.LastWonRound != 0 && run.RoundIndex > state.LastWonRound) run.RoundIndex = state.LastWonRound;

            if (!ValidRun(run) || state.LastWonRound != 0 &&
                (assets.Round(run.LevelId, state.LastWonRound) is null ||
                 (completed ? state.LastWonRound != run.RoundIndex : state.LastWonRound >= run.RoundIndex)))
                throw new InvalidDataException("Invalid saved Scarlet Gambit run");
            state = state with { Run = BalatroRunState.FromProto(run) };
        } else if (state.LastWonRound != 0 || state.TotalRefreshes != 0 || state.NormalCleared || state.AppliedBlindGoldDelta != 0 ||
                   state.TotalGoldGained != 0)
            throw new InvalidDataException("Scarlet Gambit metadata exists without a run");

        _state = state;
        AcceptLoadedState();
    }
}
