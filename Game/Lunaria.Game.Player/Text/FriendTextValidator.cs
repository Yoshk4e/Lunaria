using System.Text;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Text;

public readonly record struct FriendTextResult(string Text, int Code);
public readonly record struct FriendTextRules(int Limit, bool AllowEmpty, EnmTextCode Invalid, EnmTextCode TooLong);

public static class FriendTextValidator
{
    private const int NonAsciiWidth = 2;

    public static FriendTextResult Search(ReadOnlySpan<byte> bytes, GameData assets) => Validate(bytes, assets.RoleNaming,
        new(assets.Friends.SearchKeywordLength, false, EnmTextCode.EnmTextInvalidArgs, EnmTextCode.EnmTextInvalidArgs));

    public static FriendTextResult Remark(ReadOnlySpan<byte> bytes, GameData assets)
    {
        if (bytes.Length > (int)EnmSizeLimit.MaxFriendRemarkNameLen) return new("", (int)EnmTextCode.EnmTextFriendRemarkNameTooLong);

        return Validate(bytes, assets.RoleNaming, new(assets.Friends.RemarkLength, true,
            EnmTextCode.EnmTextFriendRemarkNameInvalid, EnmTextCode.EnmTextFriendRemarkNameTooLong));
    }

    private static FriendTextResult Validate(ReadOnlySpan<byte> bytes, RoleNamingAssets characters, FriendTextRules rules)
    {
        var decoded = TextValidator.AsUtf8(bytes);
        if (decoded is null) return new("", (int)rules.Invalid);

        var text = string.Concat(decoded.Where(character => character is not (' ' or '\t' or '\r' or '\n' or '\v' or '\f')));
        if (text.Length == 0) return new(text, rules.AllowEmpty ? 0 : (int)EnmTextCode.EnmTextFriendSearchKeywordEmpty);

        var length = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || characters.CharacterWeight(rune.Value) is null) return new("", (int)rules.Invalid);

            length += rune.IsAscii ? 1 : NonAsciiWidth;
        }
        return new(text, length > rules.Limit ? (int)rules.TooLong : 0);
    }
}
