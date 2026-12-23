using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCOutsideAttribDetailsQueryRsp OutsideAttributeDetails(ulong id)
    {
        using var operation = BeginOperation();

        if (KnownTrials().FirstOrDefault(row => row.InstanceId == id) is {} trial)
            return new() { InstId = id, Data = { TempTeams.AttributeDetails(TrialContext(trial), id, trial.Hp, trial.Liquid) } };

        if (Characters.Get(id) is not {} character)
            return new() { Result = (int)EnmTextCode.EnmTextCharacterNotExist, InstId = id };

        var profile = assets.Characters.AttributeProfile(character.CharacterId, character.Level, character.BreakLevel);

        return new() {
            InstId = id, Data = {
                assets.Attribs.Details(profile, assets.Characters.WithoutBreakGrowth(profile),
                    OutsideAttributes(id), SourcedBonusModifiers(id))
            }
        };
    }
}
