using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private int CheckCharacterSkinItem(uint item) => assets.CharacterSkins.ForToken(item) is not { } skin
        ? (int)EnmTextCode.EnmTextCharacterSkinNotExist
        : Characters.HasSkin(skin.Id) ? (int)EnmTextCode.EnmTextCharacterSkinAlreadyUnlocked : 0;

    private void UnlockCharacterSkin(PCharacterSkinTable skin, EnmItemReason reason)
    {
        Characters.UnlockSkin(skin.Id);
        _changes.Add(new SCCharacterSkinUnlockNtf { UnlockedSkinIds = { skin.Id } });
        RedPoints.Add((uint)ServerRedPoint.CharacterSkinNew, [skin.Id]);

        if (skin.UnlockGainItems.Count == 0) return;
        var rewards = GrantRewards(skin.UnlockGainItems.Select(id => new ItemGrant(id, 1)), reason);
        foreach (var message in rewards.Presentation) _changes.Add(message);
    }

    public SCCharacterChangeSkinRsp ChangeCharacterSkin(ulong instance, uint skin)
    {
        using var operation = BeginOperation();
        var code = assets.FunctionDisable.IsDisabled(SystemFunction.SwitchCharacterSkin)
                   && CurrentTeamData()?.TeamData?.MemberData.FirstOrDefault(member =>
                       member.MemberSlotId == (ActiveTemporaryTeam?.Slot ?? Teams.UsingMemberSlot))?.InstId == instance
            ? (int)EnmTextCode.EnmTextSystemDisabledByAdmin
            : Characters.ChangeSkin(instance, skin);

        return new() { Result = code, InstId = instance, SkinId = Characters.EquippedSkin(instance) };
    }
}
