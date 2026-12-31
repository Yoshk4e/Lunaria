using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client loads a house interior from the open world, but gets stuck at 90% when it logs in to one.</summary>
[Collection("quest-gameplay")]
public sealed class HouseInteriorLoginTests(QuestGameplayFixture fixture)
{
    private const ulong District = 100001002005;
    private static readonly (int X, int Y, int Z) Door = (65699, 64580, 43246);

    private Player Reload(Player player)
    {
        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
        return restored;
    }

    [Theory]
    [InlineData(802001001001ul)]
    [InlineData(803001001001ul)]
    [InlineData(804001001001ul)]
    public void QuittingInsideAHouseLogsInAtItsDoor(ulong interior)
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(District, fixture.Data.Starter.Savepoint, [], [], (1, 2, 3));
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        Assert.True(player.Map.SyncPosition(Door));
        Assert.Equal(0, player.Map.BeginEnter(interior, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        Assert.Equal(interior, player.Map.MapId);

        var restored = Reload(player);

        Assert.Equal(District, restored.Map.MapId);
        Assert.Equal(Door, restored.Map.Position);
        Assert.Null(restored.Map.ReturnPoint);
    }
}
