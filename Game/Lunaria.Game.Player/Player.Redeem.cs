using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    /// <summary>The "Your Redeemed Rewards" row of P_TemplateMailTable.</summary>
    private const uint RedeemedRewardsMail = 31100018;

    private readonly TrackedSet<string> __tracked_redeemedCodes = [];
    [Tracked]
    private partial TrackedSet<string> _redeemedCodes { get; }

    public IReadOnlyList<string> RedeemedCodes => _redeemedCodes.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Each character can redeem a code once, unless it is reusable. The rewards arrive by mail.</summary>
    public EnmTextCode RedeemCode(string code)
    {
        using var operationTime = BeginOperation();
        if (string.IsNullOrWhiteSpace(code)) return EnmTextCode.EnmTextRedeemError;
        if (assets.RedeemCodes.Find(code) is not { } entry) return EnmTextCode.EnmTextRedeemNotFound;
        if (!entry.Reusable && _redeemedCodes.Contains(entry.Code)) return EnmTextCode.EnmTextRedeemAlreadyDone;
        if (entry.ExpiresAt <= UtcNow) return EnmTextCode.EnmTextRedeemIneligible;

        ExpireMailBeforeClaim();
        var sent = entry.Mail is { } letter ?
            SendLetter(letter, entry.Rewards, UtcNow, UtcNow) :
            NotifyMail(Mails.SendFromTemplate(Guid, RedeemedRewardsMail, entry.Rewards, UtcNow.ToUnixTimeSeconds()));
        if (!sent) return EnmTextCode.EnmTextRedeemInternal;

        _redeemedCodes.Add(entry.Code);
        return EnmTextCode.EnmTextOk;
    }

    internal void LoadRedeemedCodes(IEnumerable<string> codes)
    {
        _redeemedCodes.Clear();
        foreach (var code in codes.Where(code => code.Length > 0)) _redeemedCodes.Add(code);
    }
}
