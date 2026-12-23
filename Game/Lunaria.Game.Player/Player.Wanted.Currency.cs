using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    internal void SyncWantedCurrency(CmdWantedResource before)
    {
        if (Wanted.CoinsCurrent != before.CoinsCurrent) NotifyWantedCurrency(Wanted.CurrencyId);
    }

    private uint WantedCurrencyCount(uint itemId) => Wanted.CurrencyId == itemId ? Wanted.CoinsCurrent : 0;

    private CmdItem WantedCurrencyItem(uint itemId) => new() {
        ItemId = itemId, ItemNum = WantedCurrencyCount(itemId), IsNew = false, ExpireTime = 0
    };

    private void NotifyWantedCurrency(uint itemId)
    {
        if (itemId != 0)
            _changes.Add(new SCItemBagChangeNtf { Reason = EnmItemReason.EnmItemChangeNormal, Items = { WantedCurrencyItem(itemId) } });
    }
}
