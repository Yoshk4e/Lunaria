using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestTeleportTests(QuestGameplayFixture fixture)
{
    private Player LoadedPlayer()
    {
        var player = new Player(1, fixture.Data);
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        return player;
    }

    [Fact]
    public void LocalTeleportRecordsItsDestination()
    {
        var player = LoadedPlayer();
        Assert.Equal(0, player.Map.CheckTeleport(0, new Vector3Int { X = 123, Y = -456, Z = 789 }));
        Assert.Equal((123, -456, 789), player.Map.Position);
        Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
    }

    [Fact]
    public void LocalTeleportDuringLoadingPreservesPosition()
    {
        var player = new Player(1, fixture.Data);
        player.Map.BeginEnter(0, 0);
        var previous = player.Map.Position;
        Assert.NotEqual(0, player.Map.CheckTeleport(0, new Vector3Int { X = 123 }));
        Assert.Equal(previous, player.Map.Position);
    }

    [Fact]
    public void MissingLocalDestinationIsRejected()
    {
        var player = LoadedPlayer();
        var previous = player.Map.Position;
        Assert.NotEqual(0, player.Map.CheckTeleport(0, null));
        Assert.Equal(previous, player.Map.Position);
    }

    [Fact]
    public void NamedTeleportRequiresUnlock()
    {
        var player = LoadedPlayer();
        var teleport = fixture.Data.Maps.NpcPositions([100001001001ul])
            .First(row => fixture.Data.Maps.TeleportExists(row.Id)).Id;
        var previousMap = player.Map.MapId;
        var previous = player.Map.Position;
        Assert.NotEqual(0, player.Map.CheckTeleport(teleport, null));
        Assert.Equal(0, player.Map.UnlockTeleport(teleport));
        Assert.Equal(0, player.Map.CheckTeleport(teleport, new Vector3Int { X = 123 }));
        Assert.Equal(0, player.Map.CheckTeleport(teleport, null));
        Assert.Equal(previousMap, player.Map.MapId);
        Assert.Equal(previous, player.Map.Position);
    }

    [Fact]
    public void UnknownNamedTeleportIsRejected()
    {
        var player = LoadedPlayer();
        Assert.NotEqual(0, player.Map.CheckTeleport(ulong.MaxValue, null));
    }
}
