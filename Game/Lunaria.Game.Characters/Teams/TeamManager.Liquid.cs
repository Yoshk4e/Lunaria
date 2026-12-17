using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Characters;

public sealed partial class TeamManager : TrackedObject
{
    public IReadOnlyList<CharacterTemporaryLiquid> CharacterLiquid(uint teamId) =>
        Get(teamId)?.Members.Select(member => new CharacterTemporaryLiquid {
            CharaUid = member.InstId,
            Value = member.TemporaryLiquid
        }).ToArray() ?? [];

    public bool ApplyCharacterLiquid(IEnumerable<CharacterTemporaryLiquid> values)
    {
        if (CurrentTeam() is not { } team)
            return false;
        var updates = values.DistinctBy(value => value.CharaUid)
            .ToDictionary(value => value.CharaUid, value => Math.Min(value.Value, (uint)TeamLiquid.MaxBasisPoints));
        var members = team.Members.Select(member => updates.TryGetValue(member.InstId, out var value)
            ? member with { TemporaryLiquid = value } : member).ToArray();
        if (members.SequenceEqual(team.Members))
            return false;
        Replace(team with { Members = members });
        return true;
    }

    /// <summary>The client applies this to the active team and ignores the team selectors.</summary>
    public SCTemporaryLiquidPoolNtf TemporaryLiquidNotification()
    {
        var team = CurrentTeam();

        return new SCTemporaryLiquidPoolNtf {
            TeamType = 0,
            TeamSrc = new TeamSrc { Src = team?.TeamId ?? Current, SrcExt = 0 },
            CharacterTemporaryLiquid = { CharacterLiquid(team?.TeamId ?? Current) }
        };
    }
}
