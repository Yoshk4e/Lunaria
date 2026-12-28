using Lunaria.Game.Characters;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public void LoadTemporaryTeams(
        IEnumerable<TemporaryTeamSelection> selections,
        ActiveTemporaryTeam? active,
        ActiveTemporaryTeam? suspended = null
    )
    {
        _temporarySelections.Clear();
        ActiveTemporaryTeam = null;
        SuspendedStoryTeam = null;

        foreach (var selection in selections)
            if (ValidTemporarySource(selection.Type, selection.Source, selection.SourceExt)
                && ValidSelection(selection))
                _temporarySelections[(selection.Type, selection.Source, selection.SourceExt)] = selection;

        if (suspended is not null && ValidTemporarySource(suspended.Type, suspended.Source, suspended.SourceExt))
            SuspendedStoryTeam = RestoreActive(suspended);

        if (active is not null && ValidTemporarySource(active.Type, active.Source, active.SourceExt))
            ActiveTemporaryTeam = RestoreActive(active);

        foreach (var trial in KnownTrials())
            Guid.Adopt(trial.InstanceId);
        RefreshTrialAttributes(notify: false);
    }

    private ActiveTemporaryTeam? RestoreActive(ActiveTemporaryTeam team)
    {
        var selection = new TemporaryTeamSelection(team.Type, team.Source, team.Members) {
            SourceExt = team.SourceExt, TeamId = team.TeamId, Trials = team.Trials
        };

        if (team.Members.Count == 0 || !ValidSelection(selection))
            return null;

        if (team.Runs is { } runs && (team.Type is not (EnmTmpTeamType.Dungeon or EnmTmpTeamType.Abyss)
                                     || runs.Select(run => run.InstanceId).Distinct().Count() != runs.Count
                                     || runs.Any(run => team.Members.All(member => member.InstId != run.InstanceId)
                                                        || run.Hp < 0 || run.Hp > Characters.MaxHp(run.InstanceId)
                                                        || run.Liquid < 0 || run.Liquid > Characters.PermanentLiquidMax(run.InstanceId))))
            return null;

        return team with {
            Slot = team.Members.Any(member => member.Slot == team.Slot) ? team.Slot : team.Members.Min(member => member.Slot)
        };
    }

    private bool ValidSelection(TemporaryTeamSelection selection)
    {
        var members = selection.Members;

        if (members.Count == 0)
            return selection.Type == EnmTmpTeamType.Abyss && selection.TeamId == selection.Source && selection.Trials.Count == 0;

        if (members.Count > TeamManager.MaxMembers
            || members.Any(member => member.Slot is 0 or > TeamManager.MaxMembers || member.TemporaryLiquid > TeamLiquid.MaxBasisPoints)
            || members.Select(member => member.Slot).Distinct().Count() != members.Count
            || members.Select(member => member.InstId).Distinct().Count() != members.Count
            || members.Select(member => member.CharacterId).Distinct().Count() != members.Count)
            return false;

        var (gemCode, _) = selection.Type == EnmTmpTeamType.Wanted && Wanted.MatchesRun((uint)selection.Source) ?
            CheckWantedGems((uint)selection.Source, Teams.ToTeamData(selection.TeamId, TeamManager.DefaultTeamName, members)) :
            Teams.CheckGems(members.Select(member => (member.Slot,
                    member.Gems.Select((gem, index) => ((uint)index + 1, gem)))),
                gem => Bag.CountOf(gem) > 0, assets.Progression.MaxGemCost(Progress.EarnedWorldLevel));

        if (gemCode != 0)
            return false;

        var dungeonTrial = selection.Type == EnmTmpTeamType.Dungeon && selection.Trials.Count > 0;

        if (selection.Type is not (EnmTmpTeamType.World or EnmTmpTeamType.Map) && !dungeonTrial)
            return selection.TeamId == selection.Source && selection.Trials.Count == 0
                                                        && members.All(member =>
                                                            Characters.Get(member.InstId)?.CharacterId == member.CharacterId);

        var config = dungeonTrial ?
            assets.Dungeons.Dungeons.Any(dungeon => dungeon.DungeonTypeId == selection.Source
                                                    && dungeon.TmpTeamId == selection.TeamId) ?
                assets.TmpTeams.GetBySrc(selection.TeamId) :
                null :
            assets.TmpTeams.Resolve(selection.Type, selection.Source, selection.SourceExt);

        return config is not null && config.Id == selection.TeamId && selection.Trials.Count == members.Count
               && members.All(member => !Characters.Owns(member.InstId) && member.InstId != 0
                                                                        && selection.Trials.Count(trial => trial.InstanceId == member.InstId &&
                                                                            trial.Hp >= 0 && trial.Liquid >= 0
                                                                            && config.TmpCharacters.Contains(trial.TemplateId)
                                                                            && trial.CharacterId == member.CharacterId
                                                                            && assets.TmpTeams.Member(trial.TemplateId) is { } template
                                                                            && assets.TmpTeams.CharacterId(template,
                                                                                (EnmGender)(Roles.Active()?.Gender ?? 0)) ==
                                                                            member.CharacterId) == 1);
    }
}
