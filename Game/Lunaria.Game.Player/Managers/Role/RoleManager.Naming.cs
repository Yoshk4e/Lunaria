using System.Diagnostics.CodeAnalysis;
using Lunaria.Game.Player.Text;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class RoleManager
{
    public static int? ValidatePlaceholder(ReadOnlySpan<byte> raw, [NotNullWhen(true)] out string? name)
    {
        name = TextValidator.AsUtf8(raw);

        if (name is null || name.Length == 0)
            return (int)EnmTextCode.EnmTextIllegalRoleName;

        if (raw.Length > (int)EnmSizeLimit.MaxNameLen)
            return (int)EnmTextCode.EnmTextRoleNameTooLong;

        return null;
    }

    /// <summary>The client needs separate results for gender and both names.</summary>
    public NamingOutcome CheckNaming(
        EnmGender gender,
        ReadOnlySpan<byte> roleName,
        ReadOnlySpan<byte> secondRoleName,
        RoleNamingAssets rules
    )
    {
        if (NamingTarget() is not {} target)
            return NamingOutcome.Rejected((int)EnmTextCode.EnmTextNotAccLogin);

        if (target.Initialized)
            return new NamingOutcome((int)EnmTextCode.EnmTextGenderSetted,
                (int)EnmTextCode.EnmTextRoleNameSetted, (int)EnmTextCode.EnmTextRoleNameSetted);

        var genderResult = gender is EnmGender.Male or EnmGender.Female ? 0 : (int)EnmTextCode.EnmTextGenderParamWrong;

        var nameResult = TextValidator.ValidatePlayerName(roleName, rules) ?? 0;
        var secondResult = TextValidator.ValidatePlayerName(secondRoleName, rules) ?? 0;

        if (nameResult == 0 && secondResult == 0 && roleName.SequenceEqual(secondRoleName))
            secondResult = (int)EnmTextCode.EnmTextRoleNameSame;
        return new NamingOutcome(genderResult, nameResult, secondResult);
    }

    /// <summary>Auto-creation can send naming before CS_ROLE_LOGIN. Use the newest role in that case.</summary>
    public RoleState? NamingTarget() => Active() ?? Newest();
}
