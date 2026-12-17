using Lunaria.Game.Characters;
using Lunaria.Game.Characters.Teams;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private TrialCharacterContext TrialContext(TrialVitals trial) =>
        TrialContext(assets.TmpTeams.Member(trial.TemplateId)! with { CharacterId = trial.CharacterId });

    private TrialCharacterContext TrialContext(PTmpCharacterTable character)
    {
        var owned = Characters.InstanceOf(character.CharacterId);
        return new(character, assets.TmpTeams.Training(character.Id, Progress.WorldLevel),
            owned is null ? 0 : Skills.ConstellationLevel(owned.InstId), BuffModifiers().ToArray());
    }

    internal void RefreshTrialAttributes(uint? character = null, bool notify = true)
    {
        var trials = KnownTrials().Where(trial => character is null || trial.CharacterId == character).ToArray();
        if (trials.Length == 0)
            return;
        var updates = trials.ToDictionary(trial => trial.InstanceId, NormalizeTrial);
        foreach (var (key, selection) in _temporarySelections.ToArray())
        {
            var next = selection.Trials.Select(trial => updates.GetValueOrDefault(trial.InstanceId, trial)).ToArray();
            if (!next.SequenceEqual(selection.Trials))
                _temporarySelections[key] = selection with { Trials = next };
        }
        if (ActiveTemporaryTeam is { } active)
        {
            var next = active.Trials.Select(trial => updates.GetValueOrDefault(trial.InstanceId, trial)).ToArray();
            if (!next.SequenceEqual(active.Trials))
                ActiveTemporaryTeam = active with { Trials = next };
        }
        if (SuspendedStoryTeam is { } suspended)
        {
            var next = suspended.Trials.Select(trial => updates.GetValueOrDefault(trial.InstanceId, trial)).ToArray();
            if (!next.SequenceEqual(suspended.Trials))
                SuspendedStoryTeam = suspended with { Trials = next };
        }
        if (notify)
            foreach (var batch in updates.Values.Chunk(TeamManager.MaxMembers))
                _changes.Add(new SCTmpCharacterAttrChangedNtf {
                    List = { batch.Select(trial => TempTeams.AttribDataOf(TrialContext(trial), trial.InstanceId, trial.Hp, trial.Liquid)) }
                });
    }

    private TrialVitals NormalizeTrial(TrialVitals trial)
    {
        var context = TrialContext(trial);
        return trial with {
            Hp = Math.Clamp(trial.Hp, 0, TempTeams.MaxHp(context)),
            Liquid = Math.Clamp(trial.Liquid, 0, TempTeams.MaxLiquid(context))
        };
    }
}
