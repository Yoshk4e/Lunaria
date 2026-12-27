using Lunaria.Game.Limits;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCMiniDiamondPowerExchangeRsp ExchangeStamina(uint exchangeId)
    {
        using var operation = BeginOperation();
        return new SCMiniDiamondPowerExchangeRsp {
            ExchangeId = exchangeId,
            Result = BuyStamina(exchangeId, UtcNow)
        };
    }

    private int BuyStamina(uint exchangeId, DateTimeOffset now)
    {
        if (assets.StaminaExchanges.Exchange(exchangeId) is not {} exchange)
            return (int)EnmTextCode.EnmTextMiniStaminaExchangeNotValid;

        var group = exchange.LimitGroupId;
        var used = Limits.CountOf(group, now);
        if (assets.Limits.Cap(group) is {} cap && used >= cap)
            return (int)EnmTextCode.EnmTextCountGroupLimit;

        var currency = (int)exchange.MoneyType;
        var price = assets.StaminaExchanges.Price(exchange, (ulong)used + 1);
        if (!Wallet.CanAfford(currency, price))
            return (int)EnmTextCode.EnmTextMoneyNotEnough;

        var meterCheck = CheckStaminaExchange(exchange, now);
        if (meterCheck != 0)
            return meterCheck;

        var result = Purchase([], [(currency, price)], () => {
            var limit = Limits.Consume(group, 1, now);
            if (limit != 0)
                return limit;

            ApplyStaminaExchange(exchange, now);
            var count = Limits.CountOf(group, now);
            _changes.Add(new SCLimitGroupNtf { Groups = { LimitGroupManager.ToCmdLimitGroup(group, count) } });
            return 0;
        });

        return result == (int)EnmTextCode.EnmTextItemNotEnough ? (int)EnmTextCode.EnmTextMoneyNotEnough : result;
    }

    private int CheckStaminaExchange(PStaminaExchangeTable exchange, DateTimeOffset now)
    {
        if (exchange.StaminaType == StaminaType.IntelCenter)
        {
            IntelRiskData();
            return IntelRisk.CheckAdd(exchange.ExchangeCount);
        }

        if (Progress.Regenerate(now) > 0)
            Gameplay.Publish(new StaminaChanged(Progress.Stamina));

        return exchange.ExchangeCount > Progress.StaminaMax - Progress.Stamina
            ? (int)EnmTextCode.EnmTextStaminaRecoverMax
            : 0;
    }

    private void ApplyStaminaExchange(PStaminaExchangeTable exchange, DateTimeOffset now)
    {
        if (exchange.StaminaType == StaminaType.IntelCenter)
        {
            IntelRisk.Add(exchange.ExchangeCount);
            _changes.Add(IntelRiskNotification());
            return;
        }

        if (Progress.AddStamina((int)exchange.ExchangeCount, now) != 0)
            throw new InvalidOperationException("Validated stamina exchange could not grant stamina");

        Gameplay.Publish(new StaminaChanged(Progress.Stamina));
    }
}
