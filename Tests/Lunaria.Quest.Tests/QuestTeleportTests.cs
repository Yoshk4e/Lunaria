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
    public void ScriptedSubLevelSavesMapAndPosition()
    {
        const ulong airshipMap = 205001001001;
        var player = LoadedPlayer();
        // A fresh role starts in another world; this step runs after the airship entry.
        Assert.Equal(0, player.Map.BeginEnter(airshipMap, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        player.Tasks.Load([(1u, 10001u, 1000189ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        var spawn = fixture.Data.Maps.SpawnPos(205002001001)!.Value;
        Assert.Equal(0, player.CheckTeleport(0, new Vector3Int { X = spawn.X, Y = spawn.Y, Z = spawn.Z }));
        Assert.Equal(205002001001ul, player.Map.MapId);
        Assert.Equal(spawn, player.Map.Position);
        Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        Assert.Equal(spawn, player.Map.Position);
    }

    [Fact]
    public void LocalTeleportDoesNotGuessAnotherMap()
    {
        var player = LoadedPlayer();
        var originalMap = player.Map.MapId;
        var spawn = fixture.Data.Maps.SpawnPos(205002001001)!.Value;
        Assert.Equal(0, player.CheckTeleport(0, new Vector3Int { X = spawn.X, Y = spawn.Y, Z = spawn.Z }));
        Assert.Equal(originalMap, player.Map.MapId);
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
            .First(row => fixture.Data.Maps.TeleportExists(row.Id) && !fixture.Data.Maps.IsDefaultTeleport(row.Id)).Id;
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
    public void DefaultTeleportNeedsNoUnlock()
    {
        // Lower end of the door used by step 11010055 of the main story.
        const ulong basementDoor = 11232403;
        var player = LoadedPlayer();
        Assert.DoesNotContain(basementDoor, player.Map.UnlockedTeleports);
        Assert.Equal(0, player.CheckTeleport(basementDoor, new Vector3Int { X = 44213, Y = 117105, Z = 31698 }));

        var map = fixture.Data.Maps.Teleport(basementDoor)!.MapId;
        Assert.Equal(0, player.Map.BeginEnter(map, basementDoor).Code);
        Assert.Equal(map, player.Map.MapId);
    }

    [Fact]
    public void UnknownNamedTeleportIsRejected()
    {
        var player = LoadedPlayer();
        Assert.NotEqual(0, player.Map.CheckTeleport(ulong.MaxValue, null));
    }
}
