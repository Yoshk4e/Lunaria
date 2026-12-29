using Lunaria.Game.Characters;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCTmpTeamUpdateGemRsp UpdateTemporaryTeamGems(uint type, TmpTeamData? proposed)
    {
        var reply = new SCTmpTeamUpdateGemRsp { TeamType = type, Result = (int)EnmTextCode.EnmTextWrongParam };
        var kind = (EnmTmpTeamType)type;

        if (proposed?.TeamSrc is not {} source || proposed.TeamData is not {} data
                                               || Battles.Current is not null || !ValidTemporarySource(kind, source.Src, source.SrcExt))
            return reply;

        var active = ActiveTemporaryTeam;
        var isActive = active is not null && active.Type == kind && active.Source == source.Src && active.SourceExt == source.SrcExt;

        var selection = isActive ?
            new TemporaryTeamSelection(kind, source.Src, active!.Members) {
                SourceExt = source.SrcExt, TeamId = active.TeamId, Trials = active.Trials
            } :
            Selection(kind, source.Src, source.SrcExt);

        if (selection is null || data.TeamId != selection.TeamId || data.MemberData.Count != selection.Members.Count
            || data.MemberData.Select(member => member.MemberSlotId).Distinct().Count() != data.MemberData.Count
            || data.MemberData.Any(member => !selection.Members.Any(current => current.Slot == member.MemberSlotId
                                                                               && current.InstId == member.InstId &&
                                                                               current.CharacterId == member.CharacterId)))
            return reply;

        var (code, gems) = kind == EnmTmpTeamType.Wanted ?
            CheckWantedGems((uint)source.Src, data) :
            Teams.CheckGems(data.MemberData.Select(member =>
                    (member.MemberSlotId, member.GemSlots.Select(gem => (gem.GemSlotId, gem.GemItemid)))),
                gem => Bag.CountOf(gem) > 0, assets.Progression.MaxGemCost(Progress.EarnedWorldLevel));
        reply.Result = code;

        if (code != 0)
            return reply;

        var members = selection.Members.Select(member => member with { Gems = gems.GetValueOrDefault(member.Slot) ?? [] }).ToArray();
        _temporarySelections[(kind, source.Src, source.SrcExt)] = selection with { Members = members };

        if (isActive)
            ActiveTemporaryTeam = active! with { Members = members };

        if (kind != EnmTmpTeamType.Wanted) RefreshAchievements();
        reply.TmpTeamData = new TmpTeamData {
            TeamSrc = source.Clone(), TeamData = TemporaryTeamData(selection with { Members = members })
        };
        return reply;
    }
}
