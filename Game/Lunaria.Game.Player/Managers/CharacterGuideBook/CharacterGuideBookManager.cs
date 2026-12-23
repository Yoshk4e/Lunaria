using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record CharacterGuideBookState(int CharacterId = 0, bool MaterialSwitchState = false);

public sealed partial class CharacterGuideBookManager(CharacterAssets assets) : TrackedObject
{
    private CharacterGuideBookState __tracked_state = new();
    [Tracked] private partial CharacterGuideBookState _state { get; set; }
    public CharacterGuideBookState State => _state;

    public SCCharacterGuideBookRsp Query() => new() {
        Result = 0,
        CharacterId = _state.CharacterId,
        MaterialSwitchState = _state.MaterialSwitchState
    };

    public SCChangeGuidingCharacterRsp Select(int characterId)
    {
        var result = 0;

        if (characterId < 0) result = (int)EnmTextCode.EnmTextWrongParam;
        else if (characterId != 0 && !assets.Exists((uint)characterId)) result = (int)EnmTextCode.EnmTextCharacterNotExist;
        // Zero clears the target. Unowned native characters can be selected for material planning.
        if (result == 0) _state = _state with { CharacterId = characterId };
        return new SCChangeGuidingCharacterRsp { Result = result, CharacterId = _state.CharacterId };
    }

    public SCChangeMaterialSwitchRsp SetMaterialSwitch(bool enabled)
    {
        _state = _state with { MaterialSwitchState = enabled };
        return new SCChangeMaterialSwitchRsp { Result = 0, MaterialSwitchState = _state.MaterialSwitchState };
    }

    public void Load(CharacterGuideBookState? saved)
    {
        var state = saved ?? new();

        if (state.CharacterId < 0 || state.CharacterId != 0 && !assets.Exists((uint)state.CharacterId))
            throw new InvalidDataException("Invalid saved guidebook character");

        _state = state;
        AcceptLoadedState();
    }
}
