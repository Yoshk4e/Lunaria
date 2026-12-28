using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client divides STAMINA_FULLTIME by 1000: in seconds it is long past and the meter reads as full.</summary>
[Collection("quest-gameplay")]
public sealed class StaminaFullTimeTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void TheFullTimeIsSentInMilliseconds()
    {
        var player = new Player(1, fixture.Data);
        Assert.Equal(0, player.Progress.SpendStamina(1, DateTimeOffset.UtcNow));

        var attr = player.StaminaFullTimeAttr();

        Assert.Equal(PlayerAttr.ValueOneofCase.ValueUint64, attr.ValueCase);
        Assert.True(DateTimeOffset.FromUnixTimeMilliseconds((long)attr.ValueUint64) > DateTimeOffset.UtcNow);
    }
}
