using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class AbyssLookupTests(QuestGameplayFixture fixture)
{
    private AbyssAssets Assets => fixture.Data.Abyss;

    [Theory]
    [InlineData(1000u, 10)]
    [InlineData(2000u, 7)]
    [InlineData(3000u, 7)]
    public void LayerCatalogsStayInLayerIndexOrder(uint abyss, int count)
    {
        var layers = Assets.Layers(abyss);

        Assert.Equal(count, layers.Count);
        Assert.Equal(Enumerable.Range(1, count).Select(index => (uint)index), layers.Select(row => row.LayerIndex));
        Assert.All(layers, row => Assert.Equal(abyss, row.AbyssId));
    }

    [Fact]
    public void EveryRoomResolvesItsOwningLayer()
    {
        foreach (var abyss in Assets.All)
            foreach (var layer in Assets.Layers(abyss.Id))
                foreach (var room in layer.RoomId)
                    Assert.Same(layer, Assets.LayerForRoom(room));

        Assert.Null(Assets.LayerForRoom(uint.MaxValue));
    }

    [Fact]
    public void LayerIdsStayScopedToTheirAbyss()
    {
        Assert.Same(Assets.Layer(1000, 1), Assets.LayerById(1000, 1001));
        Assert.Null(Assets.LayerById(2000, 1001));
        Assert.Null(Assets.LayerById(1000, uint.MaxValue));
        Assert.Empty(Assets.Layers(uint.MaxValue));
    }

    [Fact]
    public void EarlierTeamsKeepCrossAbyssRowOrdering()
    {
        var earlier = Assets.RoomsBefore(Assets.Layer(2000, 1)!).ToArray();

        Assert.Equal(10, earlier.Length);
        Assert.Same(Assets.Layer(1000, 10)!.RoomId, earlier[0]);
        Assert.Same(Assets.Layer(1000, 1)!.RoomId, earlier[^1]);
        Assert.Empty(Assets.RoomsBefore(Assets.Layer(1000, 1)!));
    }

    [Fact]
    public void EarlierRoomsUseTheSuppliedRowThreshold()
    {
        var rooms = Assets.RoomsBefore(new PAbyssLayerTable { Id = 1003 }).ToArray();

        Assert.Equal(2, rooms.Length);
        Assert.Same(Assets.Layer(1000, 2)!.RoomId, rooms[0]);
        Assert.Same(Assets.Layer(1000, 1)!.RoomId, rooms[1]);
    }

    [Fact]
    public void CachedLayerCatalogsAreReadOnly()
    {
        var layers = Assets.Layers(1000);

        Assert.Same(layers, Assets.Layers(1000));
        Assert.Throws<NotSupportedException>(() => ((IList<PAbyssLayerTable>)layers).Clear());
    }
}
