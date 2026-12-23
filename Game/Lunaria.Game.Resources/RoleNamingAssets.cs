using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class RoleNamingAssets
{
    private readonly PValidCodePointTable[] _characters;
    private readonly PNumberCodePointTable[] _numbers;

    public RoleNamingAssets(
        IEnumerable<CCreateRoleConfig> config,
        IEnumerable<PValidCodePointTable> characters,
        IEnumerable<PNumberCodePointTable> numbers
    )
    {
        var values = config.ToDictionary(row => row.Key, row => row.Value);
        NameLengthLimit = int.Parse(values[CreateRoleConstant.NameLengthLimit], CultureInfo.InvariantCulture);
        NameNumberLengthLimit = int.Parse(values[CreateRoleConstant.NameNumberLengthLimit], CultureInfo.InvariantCulture);
        _characters = characters.OrderBy(row => row.CodePointBegin).ToArray();
        _numbers = numbers.OrderBy(row => row.CodePointBegin).ToArray();

        if (NameLengthLimit <= 0 || NameNumberLengthLimit < 0 || _characters.Length == 0 || _numbers.Length == 0)
            throw new ResourceException("C_CreateRoleConfig.json", "Invalid role naming limits or missing character ranges.");
    }

    public int NameLengthLimit { get; }
    public int NameNumberLengthLimit { get; }

    public uint? CharacterWeight(int codePoint)
    {
        var left = 0;
        var right = _characters.Length - 1;

        while (left <= right)
        {
            var middle = left + (right - left) / 2;
            var range = _characters[middle];

            if (codePoint < range.CodePointBegin) right = middle - 1;
            else if (codePoint > range.CodePointEnd) left = middle + 1;
            else return range.CharLength;
        }
        return null;
    }

    public bool IsNumber(int codePoint) => _numbers.Any(range => range.Contains(codePoint));
}

// DataEnumTypeConfig.LanguageTypeEnum supplies CS_Init_Role_Gender_And_Name.language_id.
public enum RoleLanguage : uint
{
    SimplifiedChinese = 1,
    TraditionalChinese = 2,
    English = 3,
    Japanese = 4,
    Korean = 5,
    French = 6,
    German = 7,
    Russian = 8,
    Thai = 9,
    Spanish = 10,
    Portuguese = 11,
    Indonesian = 12
}
