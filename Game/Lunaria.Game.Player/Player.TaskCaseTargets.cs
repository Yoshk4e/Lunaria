using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private uint? ApplyCaseTarget(PTaskActionsTyped action, TargetEffects effects)
    {
        if ((ServerTarget)action.ServerTargetType == ServerTarget.GiveClue) return GiveTaskClues(action, effects);
        if (!TargetParameter.TryId(action.ServerParam1, out var id)) return null;
        var code = (ServerTarget)action.ServerTargetType switch {
            ServerTarget.OpenCase when id <= uint.MaxValue && assets.Cases.CaseExists((uint)id) => OpenTaskCase((uint)id, effects),
            ServerTarget.HideCase when id <= uint.MaxValue => Cases.HideCase((uint)id),
            ServerTarget.GiveEvidence when assets.Cases.Evidence(id) is { } evidence => GiveTaskEvidence(id, evidence.CaseId, effects),
            ServerTarget.DecryptEvidence => DecryptTaskEvidence(id, effects),
            ServerTarget.AdvanceCaseStage when id <= uint.MaxValue && TargetParameter.TryCount(action.ServerParam2, out var stage)
                && stage != 0 => Cases.AdvanceTaskStage((uint)id, stage, UtcNow),
            _ => (int)EnmTextCode.EnmTextInvalidArgs
        };
        if (code != 0) return null;
        FlushCaseChanges(effects.Notifications);
        return 1;
    }

    private int OpenTaskCase(uint id, TargetEffects effects)
    {
        OpenTargetCase(id, effects);
        return 0;
    }

    private uint? GiveTaskClues(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryIds(action.ServerParam1, out var ids) || ids.Any(id => assets.Cases.Clue(id) is null)) return null;
        foreach (var id in ids)
        {
            OpenTargetCase(assets.Cases.Clue(id)!.CaseId, effects);
            if (!Cases.GiveClue(id, UtcNow)) return null;
        }
        FlushCaseChanges(effects.Notifications);
        return 1;
    }

    private int GiveTaskEvidence(ulong id, uint caseId, TargetEffects effects)
    {
        OpenTargetCase(caseId, effects);
        return Cases.GiveEvidence(id) ? 0 : (int)EnmTextCode.EnmTextCaseEvidenceNotExist;
    }

    private int DecryptTaskEvidence(ulong id, TargetEffects effects)
    {
        var code = Cases.DecryptEvidence(id);
        if (code == 0) effects.Notifications.Add(new SCCaseEvidenceDecrypted { EvidenceId = id });
        return code;
    }
}
