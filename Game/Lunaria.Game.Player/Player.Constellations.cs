using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCConstellationQueryRsp QueryConstellations() => new() {
        Result = 0,
        ConstellationElems = { Characters.All.Select(character => Skills.ConstellationData(character.InstId, character.CharacterId)) }
    };

    public void ActivateConstellation(ulong id, uint point)
    {
        using var operationTime = BeginOperation();
        var code = Skills.CheckConstellation(id, point, Characters);
        if (code != 0)
        {
            _changes.Add(new SCConstellationActiveRsp { Result = code });
            return;
        }
        var character = Characters.Get(id)!;
        var item = assets.Constellations.CostItem(character.CharacterId);
        code = Purchase([new ItemGrant(item, 1)], 0,
            () => Skills.ActivateConstellation(id, point, Characters), EnmItemReason.EnmItemChangeActiveConstellationPoint);
        if (code == 0)
            Gameplay.Publish(new VitalsChanged([id]));
        _changes.Add(new SCConstellationActiveRsp {
            Result = code, ConstellationElem = Skills.ConstellationData(id, character.CharacterId)
        });
        if (code == 0)
            RefreshTrialAttributes(character.CharacterId);
    }
}
