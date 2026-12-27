using Lunaria.Common.Tracking;
using Lunaria.Game.Mail;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private readonly TrackedSet<string> __tracked_redeemedCodes = [];
    [Tracked]
    private partial TrackedSet<string> _redeemedCodes { get; }

    public IReadOnlyList<string> RedeemedCodes => _redeemedCodes.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Each character can redeem a code once. The rewards arrive by mail.</summary>
    public EnmTextCode RedeemCode(string code)
    {
        using var operationTime = BeginOperation();
        if (string.IsNullOrWhiteSpace(code)) return EnmTextCode.EnmTextRedeemError;
        if (assets.RedeemCodes.Find(code) is not {} entry) return EnmTextCode.EnmTextRedeemNotFound;
        if (_redeemedCodes.Contains(entry.Code)) return EnmTextCode.EnmTextRedeemAlreadyDone;
        if (entry.ExpiresAt <= UtcNow) return EnmTextCode.EnmTextRedeemIneligible;

        ExpireMailBeforeClaim();
        var (mail, evicted) = Mails.SendSystem(Guid, entry.Rewards, important: false, UtcNow.ToUnixTimeSeconds(),
            [new MailText("en_US", "Redemption code rewards", "Lunaria", $"The rewards for code {entry.Code} are attached.")]);
        if (mail is null) return EnmTextCode.EnmTextRedeemInternal;

        _redeemedCodes.Add(entry.Code);

        var update = new SCMailAddDelNft { AddMails = { Mails.ToMailData(mail) } };
        if (evicted is {} id) update.DelMailIds.Add(id);
        _changes.Add(update);
        return EnmTextCode.EnmTextOk;
    }

    internal void LoadRedeemedCodes(IEnumerable<string> codes)
    {
        _redeemedCodes.Clear();
        foreach (var code in codes.Where(code => code.Length > 0)) _redeemedCodes.Add(code);
    }
}
