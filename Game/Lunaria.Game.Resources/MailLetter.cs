using System.Text;
using Msg;

namespace Lunaria.Game.Resources;

/// <summary>Text and delivery options of a server-written mail. Zero expiration days means the mail never expires.</summary>
public sealed record MailLetter(string Title, string From, string Content, bool Important = false, uint ExpirationDays = 0)
{
    internal void Validate(string file, string owner)
    {
        Check("title", Title, EnmSizeLimit.MaxMailTitleLen);
        Check("sender", From, EnmSizeLimit.MaxMailFromLen);
        Check("content", Content, EnmSizeLimit.MaxMailContentLen);

        void Check(string field, string? text, EnmSizeLimit limit)
        {
            if (string.IsNullOrWhiteSpace(text) || Encoding.UTF8.GetByteCount(text) >= (int)limit)
                throw new ResourceException(file, $"{owner} needs a mail {field} shorter than {(int)limit} bytes");
        }
    }
}
