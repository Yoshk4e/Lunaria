using System.Text;
using Lunaria.Game.Player.Text;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class TextValidatorTests(BundledGameplayFixture fixture)
{
    private Game.Resources.RoleNamingAssets Rules => fixture.Data.RoleNaming;
    [Fact]
    public void AsciiName_WeightIsLength()
    {
        Assert.Equal(expected: 3u, 3 * Rules.CharacterWeight('a')!.Value);
    }

    [Fact]
    public void MultibyteChar_CountsDouble()
    {
        Assert.Equal(expected: 2u, Rules.CharacterWeight('あ')!.Value);
    }

    [Fact]
    public void EmptyName_IsRejected()
    {
        Assert.NotNull(TextValidator.ValidatePlayerName(ReadOnlySpan<byte>.Empty, Rules));
    }

    [Fact]
    public void OverBudgetName_IsRejected()
    {
        var raw = Encoding.UTF8.GetBytes(new string(c: 'a', Rules.NameLengthLimit + 1));
        Assert.NotNull(TextValidator.ValidatePlayerName(raw, Rules));
    }

    [Fact]
    public void InBudgetName_Passes()
    {
        var raw = Encoding.UTF8.GetBytes("Luna");
        Assert.Null(TextValidator.ValidatePlayerName(raw, Rules));
    }
}
