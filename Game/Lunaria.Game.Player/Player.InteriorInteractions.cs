using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCHouseInteriorCharInteractRsp InteractWithHouseCharacter(uint house, uint characterId, uint furniture)
    {
        using var operation = BeginOperation();
        if (!assets.Butlers.HasHouse(house)) return new() { Result = (int)EnmTextCode.EnmTextHouseNotInterior };
        if (!Houses.IsOwned(house)) return new() { Result = (int)EnmTextCode.EnmTextHouseNotBuy };

        var character = Characters.All.FirstOrDefault(row => row.CharacterId == characterId);

        if (character is null || furniture == 0 || !Furniture.IsPlaced(house, furniture) ||
            !assets.Furniture.CanInteract(furniture, characterId))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var code = CheckAffinityCharacter(character.InstId);
        if (code != 0) return new() { Result = code };

        var definition = assets.Furniture.Item(furniture)!;

        if (definition.Affinity > 0 && definition.CharacterIds.Contains(characterId))
            GainCharacterAffinity(character.InstId, definition.Affinity);

        RecordProgress(assets.Unlocks.ArgEvents(GlobalEventSub.InteriorCharInteract, characterId)
            .Concat(assets.Unlocks.CountEvents(GlobalEventSub.InteriorCharInteract)), 1);
        return new();
    }
}
