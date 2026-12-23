using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void UnlockProfileItem(ItemUseType useType, uint itemId)
    {
        var item = assets.Items.Get(itemId) ?? throw new InvalidOperationException($"Unknown profile item {itemId}");

        var id = item.Param is [var target] ?
            target :
            throw new InvalidOperationException($"Profile item {itemId} requires one unlock target");

        var kind = useType switch {
            ItemUseType.AddHeadIcon => ProfileCosmetic.HeadIcon,
            ItemUseType.AddHeadFrame => ProfileCosmetic.HeadFrame,
            ItemUseType.AddTitle => ProfileCosmetic.Title,
            ItemUseType.AddProfileDecoration => ProfileCosmetic.Decoration,
            _ => throw new ArgumentOutOfRangeException(nameof(useType))
        };
        if (!Profiles.Unlock(kind, id)) return;

        var value = checked((int)id);

        switch (kind)
        {
            case ProfileCosmetic.HeadIcon: _changes.Add(new SCProfileHeadIconUnlockNtf { UnlockedHeadIconList = { value } }); break;
            case ProfileCosmetic.HeadFrame: _changes.Add(new SCProfileHeadFrameUnlockNtf { UnlockedHeadFrameList = { value } }); break;
            case ProfileCosmetic.Title: _changes.Add(new SCProfileTitleUnlockNtf { UnlockedTitleList = { value } }); break;
            case ProfileCosmetic.Decoration: _changes.Add(new SCProfileDecorationUnlockNtf { UnlockedDecorationList = { value } }); break;
        }
    }
}
