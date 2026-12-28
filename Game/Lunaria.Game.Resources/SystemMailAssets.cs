using System.Text.Json;
using System.Text.Json.Serialization;
using Msg;

namespace Lunaria.Game.Resources;

/// <summary>A mail every character receives once, from its send date and once the system is unlocked.</summary>
public sealed record SystemMail(string Id, DateTimeOffset SendAt, SystemFunction UnlockedBy, IReadOnlyList<ItemGrant> Rewards, MailLetter Mail);

public sealed class SystemMailAssets
{
    private const string FileName = "system-mails.json";

    private static readonly JsonSerializerOptions Options = new(ResourceJson.Options) { Converters = { new JsonStringEnumConverter() } };

    public SystemMailAssets(string mailsFile, ItemAssets items)
    {
        if (!File.Exists(mailsFile))
            return;

        List<SystemMail> mails;

        try
        {
            mails = JsonSerializer.Deserialize<List<SystemMail>>(File.ReadAllText(mailsFile), Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new ResourceException(FileName, $"malformed system mail JSON in {mailsFile}: {ex.Message}", ex);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in mails)
        {
            if (string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id))
                throw new ResourceException(FileName, $"system mail id '{entry.Id}' is empty or listed twice");

            if (entry.Rewards is null || entry.Rewards.Count > (int)EnmSizeLimit.MaxMailAttachmentsLen)
                throw new ResourceException(FileName, $"system mail {entry.Id} needs at most {(int)EnmSizeLimit.MaxMailAttachmentsLen} rewards");

            foreach (var reward in entry.Rewards.Where(reward => reward.Count == 0 || !items.Exists(reward.ItemId)))
                throw new ResourceException(FileName, $"system mail {entry.Id} has an invalid reward {reward.ItemId}:{reward.Count}");

            if (entry.Mail is null)
                throw new ResourceException(FileName, $"system mail {entry.Id} has no text");

            entry.Mail.Validate(FileName, $"system mail {entry.Id}");
        }

        All = mails.OrderBy(mail => mail.SendAt).ToArray();
    }

    /// <summary>In send order.</summary>
    public IReadOnlyList<SystemMail> All { get; } = [];
}
