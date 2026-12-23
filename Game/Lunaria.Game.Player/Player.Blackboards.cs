using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private BlackboardContext BlackboardContext(uint group)
    {
        var poster = assets.Blackboards.Poster(group);
        var run = poster != 0 && Wanted.MatchesPoster(poster) ? Wanted.CaptureRun() : null;

        return new(group, run?.Uid ?? 0, CurrentTeamMembers(), (row, character) => {
            if (run is null) return row.InitValue;

            return row.Type switch {
                BlackboardType.WantedCoinCnt => Wanted.CoinsCurrent,
                BlackboardType.WPGemTagCnt => (ActiveTemporaryTeam?.Type == EnmTmpTeamType.Wanted ?
                        ActiveTemporaryTeam.Members :
                        Selection(EnmTmpTeamType.Wanted, run.EntryId, 0)?.Members ?? [])
                    .FirstOrDefault(member => member.InstId == character)?.Gems.Count(id => id != 0
                                                                                            && assets.WantedGems.Get(id)?.GemTag
                                                                                                .Contains(row.Params.Single()) == true) ?? 0,
                BlackboardType.WPBlessLeagueCnt => Wanted.ToResource().Bonds.Where(bond => bond.Id == row.Params.Single())
                    .Sum(bond => bond.Point),
                _ => throw new InvalidOperationException($"Unsupported derived blackboard type {row.Type}")
            };
        });
    }

    public SCBlackboardQueryRsp QueryBlackboards(uint group) => Blackboards.Query(BlackboardContext(group));

    public SCBlackboardUpdateRsp UpdateBlackboards(CSBlackboardUpdateReq request)
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextBattleStateNotMatch };

        var context = BlackboardContext(request.GroupId);

        if (assets.Blackboards.Poster(request.GroupId) != 0 && context.Run == 0)
            return new() { Result = (int)EnmTextCode.EnmTextBattleStateNotMatch };

        var code = Blackboards.CheckUpdate(context, request.Chars);
        if (code == 0) Blackboards.Apply(context, request.Chars);
        return new() { Result = code };
    }

    private bool ValidBattleBlackboard(EBattleType type, uint group) => group == 0
                                                                        || type == EBattleType.EnmBattleTypeWanted &&
                                                                        Wanted.MatchesPoster(assets.Blackboards.Poster(group));
}
