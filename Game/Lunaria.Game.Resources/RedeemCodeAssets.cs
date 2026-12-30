using System.Text.Json;
using Msg;

namespace Lunaria.Game.Resources;

/// <summary>A code without an expiry date stays valid. A code without its own mail uses the client template. A reusable code has no per-character limit.</summary>
public sealed record RedeemCode(
    string Code,
    IReadOnlyList<ItemGrant> Rewards,
    DateTimeOffset? ExpiresAt = null,
    MailLetter? Mail = null,
    bool Reusable = false
);

public sealed class RedeemCodeAssets
{
    private const string FileName = "redeem-codes.json";

    private readonly Dictionary<string, RedeemCode> _codes = [];

    public RedeemCodeAssets(string codesFile, ItemAssets items)
    {
        if (!File.Exists(codesFile))
            return;

        List<RedeemCode> codes;

        try
        {
            codes = JsonSerializer.Deserialize<List<RedeemCode>>(File.ReadAllText(codesFile), ResourceJson.Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new ResourceException(FileName, $"malformed redeem code JSON in {codesFile}: {ex.Message}", ex);
        }

        foreach (var entry in codes)
        {
            var code = Normalize(entry.Code ?? "");

            if (code.Length == 0)
                throw new ResourceException(FileName, "a redeem code is empty");

            if (entry.Rewards is not { Count: > 0 and <= (int)EnmSizeLimit.MaxMailAttachmentsLen })
                throw new ResourceException(FileName, $"redeem code {code} needs between 1 and {(int)EnmSizeLimit.MaxMailAttachmentsLen} rewards");

            foreach (var reward in entry.Rewards.Where(reward => reward.Count == 0 || !items.Exists(reward.ItemId)))
                throw new ResourceException(FileName, $"redeem code {code} has an invalid reward {reward.ItemId}:{reward.Count}");

            entry.Mail?.Validate(FileName, $"redeem code {code}");

            if (!_codes.TryAdd(code, entry with { Code = code }))
                throw new ResourceException(FileName, $"redeem code {code} is listed twice");
        }
    }

    public IReadOnlyCollection<RedeemCode> All => _codes.Values;

    public RedeemCode? Find(string code) => _codes.GetValueOrDefault(Normalize(code));

    /// <summary>The client removes whitespace and sends codes in upper case.</summary>
    private static string Normalize(string code) =>
        string.Concat(code.Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
}
