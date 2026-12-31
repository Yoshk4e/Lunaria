using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private int BlindBoxAccess(uint activity)
    {
        if (assets.BlindBoxes.Activity(activity) is null) return (int)EnmTextCode.EnmTextBlindboxActivityNotFound;

        return Activities.IsOpen(activity, ActivityContext()) ? 0 : (int)EnmTextCode.EnmTextBlindboxActivityNotOpen;
    }

    public SCBlindboxActivityDataRsp BlindBoxData(uint activity)
    {
        using var operation = BeginOperation();
        var code = BlindBoxAccess(activity);
        return new() { Result = code, Info = code == 0 ? BlindBoxes.Query(activity) : null };
    }

    public SCBlindboxDrawRsp DrawBlindBox(uint activity)
    {
        using var operation = BeginOperation();
        ExpireInventory(UtcNow);
        var reply = new SCBlindboxDrawRsp { Result = BlindBoxAccess(activity) };
        if (reply.Result != 0) return reply;

        var config = assets.BlindBoxes.Activity(activity)!;
        var drawn = BlindBoxes.Draws(activity).Select(row => row.DropId).ToHashSet();
        if (BlindBoxes.IsComplete(activity)) return new() { Result = (int)EnmTextCode.EnmTextBlindboxPoolEmpty };

        var cost = config.CoinCosts[drawn.Count];
        var token = assets.BlindBoxes.Token;
        if (OwnedItemCount(token) < cost) return new() { Result = (int)EnmTextCode.EnmTextBlindboxCoinNotEnough };

        var prize = assets.BlindBoxes.Roll(activity, drawn, RandomSources.Loot)!;
        IReadOnlyList<ItemGrant> items = cost == 0 || assets.Items.MoneyTypeOf(token) is not null ? [] : [new(token, cost)];
        IReadOnlyList<(int MoneyType, long Amount)> prices = cost > 0 && assets.Items.MoneyTypeOf(token) is {} money ? [(money, cost)] : [];

        reply.Result = Purchase(items, prices, () => {
            reply.DrawRecord = BlindBoxes.Add(activity, prize.Id, UtcNow);
            return 0;
        }, EnmItemReason.EnmItemChangeBlindboxDrawCost);
        if (reply.Result != 0) return reply;

        var delivery = GrantRewards([new(prize.ItemId, prize.ItemCount)], EnmItemReason.EnmItemChangeBlindboxDrawReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        if (cost > 0) reply.Cost.Add(new ItemIdCount { ItemId = token, Count = cost });
        reply.Info = BlindBoxes.Query(activity);
        RefreshActivitySnapshot();
        return reply;
    }
}
