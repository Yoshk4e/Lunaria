using Lunaria.Game.World;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MapSavepointTests(QuestGameplayFixture fixture)
{
    private const ulong WorldMap = 100001001001;
    private const ulong PreviewMap = 211001001001;
    private const ulong PreviewSavepoint = 1010001;
    private const ulong WorldDefaultSavepoint = 12020019;

    private MapManager PreviewPlayer()
    {
        var map = new MapManager(fixture.Data);
        map.Load(PreviewMap, PreviewSavepoint, [PreviewSavepoint], [], (1, 2, 3));
        return map;
    }

    [Fact]
    public void SharedLevelDoesNotShareSavepoints()
    {
        var map = PreviewPlayer();
        Assert.Equal(fixture.Data.Maps.Map(PreviewMap)!.LevelPath, fixture.Data.Maps.Map(WorldMap)!.LevelPath);

        Assert.Equal(0, map.BeginEnter(WorldMap, 0).Code);

        Assert.Equal(WorldDefaultSavepoint, map.Savepoint);
        Assert.Equal(fixture.Data.Maps.SavepointPos(WorldDefaultSavepoint)!.Value, map.Position);
        Assert.Equal(EnmBornPosType.EnmBornSavePoint, map.BornPosType);
        Assert.Equal((WorldMap, WorldDefaultSavepoint), map.RebornPoint());
        Assert.NotEqual(0, map.BindSavepoint(PreviewSavepoint));
    }

    [Fact]
    public void ReturningSelectsAnUnlockedLocalSavepoint()
    {
        var map = PreviewPlayer();
        Assert.Equal(0, map.BeginEnter(WorldMap, 0).Code);
        Assert.Equal(0, map.BeginEnter(PreviewMap, 0).Code);

        Assert.Equal(PreviewSavepoint, map.Savepoint);
        Assert.Equal(fixture.Data.Maps.SavepointPos(PreviewSavepoint)!.Value, map.Position);
        Assert.Equal(EnmBornPosType.EnmBornSavePoint, map.BornPosType);
    }

    [Fact]
    public void EntrySelectsUnlockedDestinationSavepoint()
    {
        var map = PreviewPlayer();
        var localPoint = fixture.Data.Maps.NpcPositions([WorldMap])
            .First(npc => fixture.Data.Maps.SavepointExists(npc.Id)).Id;
        Assert.Equal(0, map.UnlockSavepoint(localPoint));

        Assert.Equal(0, map.BeginEnter(WorldMap, 0).Code);

        Assert.Equal(localPoint, map.Savepoint);
        Assert.Equal(fixture.Data.Maps.SavepointPos(localPoint)!.Value, map.Position);
        Assert.Equal(EnmBornPosType.EnmBornSavePoint, map.BornPosType);
    }

    [Fact]
    public void ReentryPreservesPositionWithoutForeignPoint()
    {
        var map = new MapManager(fixture.Data);
        var position = (X: 156401, Y: 27876, Z: 32159);
        map.Load(WorldMap, PreviewSavepoint, [PreviewSavepoint], [], position);

        Assert.Equal(0, map.BeginEnter(0, 0).Code);

        Assert.Equal(WorldDefaultSavepoint, map.Savepoint);
        Assert.Equal(position, map.Position);
        Assert.Equal(EnmBornPosType.EnmBornPosition, map.BornPosType);
    }

    [Fact]
    public void SublevelsKeepSavepointsInTheirWorld()
    {
        const ulong airshipMap = 205001001001;
        const ulong airshipSublevel = 205002001001;
        const ulong airshipSavepoint = 20500001;
        var map = new MapManager(fixture.Data);
        map.Load(airshipMap, airshipSavepoint, [airshipSavepoint], [], (1, 2, 3));
        Assert.Equal(0, map.BeginEnter(0, 0).Code);
        Assert.Equal(0, map.FinishEnter());

        Assert.Equal(0, map.CheckSubLevelTeleport(airshipSublevel, new Vector3Int { X = 123 }));

        Assert.Equal(airshipSavepoint, map.Savepoint);
        Assert.Equal((airshipSublevel, airshipSavepoint), map.RebornPoint());
    }
}
