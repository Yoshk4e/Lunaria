using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked]
    private bool _signGiftsQueried;

    public SCSignGiftListRsp SignGiftData()
    {
        using var operationTime = BeginOperation();
        SignGifts.Attend(UtcNow);
        _signGiftsQueried = true;
        return SignGifts.Query();
    }

    public SCSignGiftClaimRsp ClaimSignGift(uint id)
    {
        using var operationTime = BeginOperation();
        SignGifts.Attend(UtcNow);
        var code = SignGifts.CheckClaim(id);
        if (code != 0) return new SCSignGiftClaimRsp { Result = code };

        var items = SignGifts.Claim(id);
        foreach (var message in GrantRewards(items, EnmItemReason.EnmItemChangeSignGift).Presentation) _changes.Add(message);
        return new SCSignGiftClaimRsp { Gift = SignGifts.Info(id), GotItems = { items.Select(SignGiftManager.ToProto) } };
    }

    private RewardDelivery DeliverSignGift(uint id)
    {
        var items = SignGifts.Buy(id, UtcNow);
        _changes.Add(new SCSignGiftDeliverNtf { Gift = SignGifts.Info(id), GotItems = { items.Select(SignGiftManager.ToProto) } });
        return GrantRewards(items, EnmItemReason.EnmItemChangeSignGift);
    }

    private void RefreshSignGifts()
    {
        foreach (var id in SignGifts.Attend(UtcNow))
            if (_signGiftsQueried)
                _changes.Add(new SCSignGiftRefreshNtf { Gift = SignGifts.Info(id) });
    }
}
