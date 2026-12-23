using System.Text;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Text;

public static class ProfileTextValidator
{
    public static int Validate(ReadOnlySpan<byte> bytes, ProfileAssets profiles, RoleNamingAssets characters, bool playStation)
    {
        var text = TextValidator.AsUtf8(bytes);
        if (text is null) return (int)EnmTextCode.EnmTextProfileIntroductionInvalid;
        if (bytes.Length > profiles.IntroductionBytes(playStation)) return (int)EnmTextCode.EnmTextProfileIntroductionTooLong;

        uint length = 0, numbers = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || profiles.IntroductionCharacterWeight(rune.Value, characters) is not {} weight)
                return (int)EnmTextCode.EnmTextProfileIntroductionInvalid;

            length += weight;
            if (characters.IsNumber(rune.Value)) numbers++;
        }
        if (length > profiles.IntroductionLength(playStation)) return (int)EnmTextCode.EnmTextProfileIntroductionTooLong;

        return playStation && numbers > profiles.IntroductionNumbers ? (int)EnmTextCode.EnmTextProfileIntroductionInvalid : 0;
    }
}
