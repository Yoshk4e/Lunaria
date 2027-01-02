using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>
/// The quests that follow a case stage. P_CaseStageTable names them in afterTaskId, but the client table comes
/// without that column. The quest of an ending is the one that advances the case past it, and every ending has exactly one.
/// A region case has no endings: its stages start the quests that the next stage needs.
/// </summary>
internal static class CaseEndingQuests
{
    private const int GiveClueTarget = 8;
    private const int CompleteCaseStageTarget = 18;
    private const int CompleteTaskTarget = 20;
    private const int AdvanceCaseStageTarget = 34;
    private const int ResetTaskTarget = 54;
    private const int StartTaskTarget = 15;

    public static IReadOnlyDictionary<ulong, uint[]> Link(GameData data)
    {
        const uint type = TaskAssets.QuestMain;
        var tasks = data.Tasks;
        var actions = tasks.TaskIds(type).ToDictionary(id => id,
            id => tasks.Steps(type, id).SelectMany(step => tasks.Actions(type, step)).Select(action => tasks.Action(type, action)!).ToArray());

        var sourced = data.PTaskAcceptTable.Values.Where(row => row.TaskType == type).Select(row => row.TaskId)
            .Concat(actions.Keys.SelectMany(id => tasks.NextTasks(type, id)))
            .Concat(actions.Values.SelectMany(rows => Targets(rows, StartTaskTarget))).ToHashSet();
        var advancing = actions.SelectMany(pair => pair.Value.Where(row => row.ServerTargetType == AdvanceCaseStageTarget)
                .Select(row => (Stage: Id(row.ServerParam2), Task: pair.Key)))
            .Where(row => row.Stage != 0).ToLookup(row => row.Stage, row => row.Task);
        var result = new Dictionary<ulong, uint[]>();

        foreach (var stage in data.PCaseStageTable.Values.Where(row => row.StageAdvanceType == CaseStageAdvanceType.Publish))
        {
            if (stage.AfterTaskId.Count > 0) continue;
            var quests = stage.NextStageList.SelectMany(next => advancing[next]).Distinct().Where(id => !sourced.Contains(id)).ToArray();
            // Nothing else starts the subquests these quests wait for. They stand by on their own map until the player gets there.
            quests = [.. quests, .. quests.SelectMany(id => Targets(actions[id], CompleteTaskTarget))
                .Where(id => actions.ContainsKey(id) && !sourced.Contains(id)).Except(quests).Distinct()];
            // Case 3001 first plays a scene on the spot, which brings the player back to the city where the quest goes on.
            // The quest closes that scene later on, and nothing else names it.
            var scenes = quests.SelectMany(id => actions[id].Where(row => row.ServerParam3 == "1"))
                .Where(row => row.ServerTargetType == ResetTaskTarget).Select(row => (uint)Id(row.ServerParam1))
                .Where(id => actions.ContainsKey(id) && !sourced.Contains(id) && tasks.Definition(type, id)!.Resettable == 0)
                .Except(quests).Distinct().ToArray();

            foreach (var scene in scenes) tasks.Chain(type, scene, quests);
            if (quests.Length > 0) result[stage.Id] = scenes.Length > 0 ? scenes : quests;
        }

        var waiting = Owners(CompleteCaseStageTarget);
        var giving = Owners(GiveClueTarget);
        var regions = data.PCaseTable.Values.Where(row => row.CaseType == CaseType.Region).Select(row => row.Id).ToHashSet();
        var stages = data.PCaseStageTable.Values.Where(row => regions.Contains(row.CaseId)).ToDictionary(row => row.Id);

        foreach (var stage in stages.Values.Where(row => row.AfterTaskId.Count == 0))
        {
            // The quest that waits for the next stage, and those that give its clues unless a started quest already does.
            var quests = stage.NextStageList.SelectMany(next => waiting[next].Concat(stages[next].ClueIdList
                    .Where(clue => !giving[clue].Any(sourced.Contains)).SelectMany(clue => giving[clue])))
                .Where(id => !sourced.Contains(id)).Distinct().ToArray();
            if (quests.Length > 0) result[stage.Id] = quests;
        }
        return result;

        ILookup<ulong, uint> Owners(int target) => actions.SelectMany(pair => pair.Value.Where(row => row.ServerTargetType == target)
            .Select(row => (Target: Id(row.ServerParam1), Task: pair.Key))).ToLookup(row => row.Target, row => row.Task);
    }

    private static IEnumerable<uint> Targets(IEnumerable<PTaskActionsTyped> rows, int target) => rows
        .Where(row => row.ServerTargetType == target && Id(row.ServerParam2) is 0 or (ulong)TaskAssets.QuestMain)
        .Select(row => (uint)Id(row.ServerParam1)).Where(id => id != 0);

    private static ulong Id(string text) => ulong.TryParse(text, out var id) ? id : 0;
}
