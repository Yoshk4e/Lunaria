using Lunaria.Game.Player.Gameplay;
using Msg;

namespace Lunaria.Game.Player;

/// <summary>Seed the roster before teams and skills need its instance IDs.</summary>
public sealed partial class Player
{
    public StarterGrant GrantStarterState()
    {
        var gender = (EnmGender)(Roles.Active()?.Gender ?? 0);
        var characters = Characters.GrantStarter(Guid, gender);
        var team = Teams.GrantStarter(Characters, gender);
        var skills = Skills.GrantStarter(Characters);
        var refused = Bag.GrantStarter();
        var wallet = Wallet.GrantStarter();

        return new StarterGrant(characters, team, skills, wallet, refused);
    }

    public bool ApplyStarterSelection()
    {
        if (Roles.Active() is not { Initialized: true } role
            || Characters.SelectStarter((EnmGender)role.Gender) is not {} character)
            return false;

        // The naming choice changes the placeholder's identity, preserving all instance references.
        Teams.RefreshCharacter(character);
        Skills.ReconcileRoster(Characters);
        Gameplay.Publish(new CharactersChanged([character.InstId]));
        _changes.Add(new SCCharacterCurTeamRsp { Result = 0, CurTeam = CurrentTeamData() });
        return true;
    }
}
