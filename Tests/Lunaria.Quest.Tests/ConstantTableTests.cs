using System.Globalization;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed class ConstantTableTests
{
    private const string TableFile = "P_BlindBoxConstTable.json";

    private static ConstantTable<BlindBoxConstant> WithValue(string value) => new(TableFile,
        new Dictionary<BlindBoxConstant, string> { [BlindBoxConstant.BlindBoxMoneyId] = value });

    [Fact]
    public void NativeNumbersKeepTheirTypeAndZeroValue()
    {
        var constants = new ConstantTable<CharacterConstant, uint>("P_CharacterConstConfig.json",
            new Dictionary<CharacterConstant, uint> { [CharacterConstant.FemaleMainCharacterID] = 0 });

        Assert.Equal(0u, constants[CharacterConstant.FemaleMainCharacterID]);
    }

    [Fact]
    public void MissingKeysIdentifyTheTableAndConstant()
    {
        var constants = new ConstantTable<BlindBoxConstant>(TableFile, new Dictionary<BlindBoxConstant, string>());

        var error = Assert.Throws<ResourceException>(() => constants.Number<uint>(BlindBoxConstant.BlindBoxMoneyId));

        Assert.Equal(TableFile, error.Path);
        Assert.Contains(nameof(BlindBoxConstant.BlindBoxMoneyId), error.Message);
    }

    [Theory]
    [InlineData("0", 0u)]
    [InlineData(" +42 ", 42u)]
    [InlineData("4294967295", uint.MaxValue)]
    public void UnsignedValuesKeepIntegerParsingRules(string value, uint expected)
    {
        Assert.Equal(expected, WithValue(value).Number<uint>(BlindBoxConstant.BlindBoxMoneyId));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("4294967296")]
    [InlineData("not a number")]
    [InlineData("1.5")]
    public void InvalidNumbersIdentifyTheTableAndKey(string value)
    {
        var error = Assert.Throws<ResourceException>(() => WithValue(value).Number<uint>(BlindBoxConstant.BlindBoxMoneyId));

        Assert.Equal(TableFile, error.Path);
        Assert.Contains(nameof(BlindBoxConstant.BlindBoxMoneyId), error.Message);
        Assert.Contains(value, error.Message);
    }

    [Fact]
    public void TextConstantsAreParsedOnlyWhenRequested()
    {
        const string text = "2026-12-31 04:00:00";

        Assert.Equal(text, WithValue(text)[BlindBoxConstant.BlindBoxMoneyId]);
    }

    [Fact]
    public void NumericReadsUseInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = ",";
            CultureInfo.CurrentCulture = culture;

            Assert.Equal(1.5m, WithValue("1.5").Number<decimal>(BlindBoxConstant.BlindBoxMoneyId));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
