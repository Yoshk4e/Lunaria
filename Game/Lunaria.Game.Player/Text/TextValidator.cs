using System.Text;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Text;

public static class TextValidator
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string? AsUtf8(ReadOnlySpan<byte> raw)
    {
        try
        {
            return StrictUtf8.GetString(raw);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    public static int? ValidatePlayerName(ReadOnlySpan<byte> raw, RoleNamingAssets rules)
    {
        var s = AsUtf8(raw);

        if (s is null || s.Length == 0)
            return (int)EnmTextCode.EnmTextIllegalRoleName;

        if (raw.Length > (int)EnmSizeLimit.MaxNameLen)
            return (int)EnmTextCode.EnmTextRoleNameTooLong;

        uint weight = 0;
        var digits = 0;

        foreach (var rune in s.EnumerateRunes())
        {
            if (rules.CharacterWeight(rune.Value) is not {} length)
                return (int)EnmTextCode.EnmTextIllegalRoleName;

            weight += length;
            if (rules.IsNumber(rune.Value)) digits++;
        }

        if (weight > rules.NameLengthLimit)
            return (int)EnmTextCode.EnmTextRoleNameTooLong;

        if (digits > rules.NameNumberLengthLimit)
            return (int)EnmTextCode.EnmTextRoleNameTooManyDigits;

        return null;
    }

    public static int? CheckText(int eventType, ReadOnlySpan<byte> text, RoleNamingAssets rules)
    {
        var illegal = (int)EnmTextCode.EnmTextCheckTextIllegal;

        var validEvent = Enum.IsDefined((FenceEventType)eventType)
                         && eventType is > (int)FenceEventType.EnmFenceEventInvalid and < (int)FenceEventType.EnmFenceEventMax;

        if (!validEvent)
            return (int)EnmTextCode.EnmTextCheckEventTypeNotExist;

        var s = AsUtf8(text);

        if (s is null || s.Length == 0 || s.Length > (int)EnmSizeLimit.MaxCheckTextLen)
            return illegal;

        if (eventType == (int)FenceEventType.EnmFenceEventName && ValidatePlayerName(text, rules) is not null)
            return illegal;

        return null;
    }
}
