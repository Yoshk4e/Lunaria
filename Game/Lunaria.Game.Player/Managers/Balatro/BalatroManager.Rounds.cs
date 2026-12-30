using Google.Protobuf;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class BalatroManager
{
    public int BeginBlind(ByteString snapshot, ulong uid)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if ((EnmBalatroRunStatus)run.RunStatus != Playing) return (int)EnmTextCode.EnmTextBalatroWrongRunStatus;
        if ((EnmBalatroBlindStatus)run.BlindStatus is not (Ready or Shopping)) return (int)EnmTextCode.EnmTextBalatroWrongBlindStatus;
        if (!ValidSnapshot(snapshot)) return (int)EnmTextCode.EnmTextInvalidArgs;

        run.ClientSnapshot = snapshot;
        run.BlindUid = uid;
        run.BlindStatus = (uint)BlindPlaying;
        run.ShopItems.Clear();
        _state = _state with { AppliedBlindGoldDelta = 0 };
        Store(run);
        return 0;
    }

    public int FinishBlind(CSBalatroBlindEndReq request, Random random)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;

        if ((EnmBalatroRunStatus)run.RunStatus != Playing || (EnmBalatroBlindStatus)run.BlindStatus != BlindPlaying)
            return (int)EnmTextCode.EnmTextBalatroWrongBlindStatus;

        var round = assets.Round(run.LevelId, run.RoundIndex)!;

        if (!ValidSnapshot(request.ClientSnapshot) || !ValidInventory(request.Inventory, run.LevelId)
                                                   || request.IsWin != (request.Score >= round.GoalPoint) ||
                                                   request.GoldDelta > assets.MaxGoldGain
                                                   || (long)run.Gold + request.GoldDelta - _state.AppliedBlindGoldDelta is < 0
                                                   or > int.MaxValue)
            return (int)EnmTextCode.EnmTextInvalidArgs;

        run.ClientSnapshot = request.ClientSnapshot;
        run.Inventory.Clear();
        run.Inventory.Add(request.Inventory);
        var goldDelta = request.GoldDelta - _state.AppliedBlindGoldDelta;
        run.Gold = checked((int)(run.Gold + goldDelta));

        _state = _state with {
            LastWonRound = request.IsWin ? run.RoundIndex : _state.LastWonRound,
            AppliedBlindGoldDelta = 0,
            TotalGoldGained = checked(_state.TotalGoldGained + (ulong)Math.Max(0, goldDelta))
        };
        var level = assets.Level(run.LevelId)!;

        if (!request.IsWin)
        {
            run.RunStatus = (uint)(_state.NormalCleared ? Win : Lose);
            run.BlindStatus = (uint)Ready;
            if (_state.NormalCleared) run.RoundIndex = _state.LastWonRound;
        } else
        {
            var completedRoundFirstPlay = run.IsFirstPlay;
            var nextRound = run.RoundIndex + 1;
            run.ShopRefreshCount = 0;

            // The client reads round_index as the round just won once the run is won or waits at the nightmare gateway,
            // and looks up the number of repeated rewards with it.
            if (assets.Round(run.LevelId, nextRound) is null)
            {
                run.RunStatus = (uint)Win;
                run.BlindStatus = (uint)Ready;
            } else if (nextRound == level.HellStartRoundIndex)
            {
                _state = _state with { NormalCleared = true, FirstPlayShopPending = completedRoundFirstPlay };
                run.RunStatus = (uint)Gateway;
                run.BlindStatus = (uint)Shopping;
            } else
            {
                run.RoundIndex = nextRound;
                VisitRound(run);
                run.BlindStatus = (uint)Shopping;
                run.ShopItems.Add(assets.RollShop(run, random, jokerUnlocked, completedRoundFirstPlay));
            }
        }
        Store(run);
        return 0;
    }

    public int ContinueHell(Random random)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if ((EnmBalatroRunStatus)run.RunStatus != Gateway) return (int)EnmTextCode.EnmTextBalatroWrongRunStatus;

        run.RoundIndex = assets.Level(run.LevelId)!.HellStartRoundIndex;
        VisitRound(run);
        run.RunStatus = (uint)Playing;
        run.BlindStatus = (uint)Shopping;
        run.ShopItems.Clear();
        run.ShopItems.Add(assets.RollShop(run, random, jokerUnlocked, _state.FirstPlayShopPending));
        _state = _state with { FirstPlayShopPending = false };
        Store(run);
        return 0;
    }

    public int SyncSnapshot(ByteString snapshot)
    {
        if (Run is not {} run) return (int)EnmTextCode.EnmTextBalatroRunNotActive;
        if (!ValidSnapshot(snapshot)) return (int)EnmTextCode.EnmTextInvalidArgs;

        run.ClientSnapshot = snapshot;
        Store(run);
        return 0;
    }
}
