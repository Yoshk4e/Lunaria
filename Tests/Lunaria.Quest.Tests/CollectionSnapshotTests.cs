using System.Text.Json;
using Google.Protobuf;
using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CollectionSnapshotTests(QuestGameplayFixture fixture)
{
    private const int MaximumApplicationFrameLength = ushort.MaxValue / 16 * 16;

    [Fact]
    public void CompleteSnapshotFitsOneFrame()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(fixture.AssetsPath, "tables", "P_WorldCollectObjTable.json")));
        var blocks = table.RootElement.GetProperty("P_WorldCollectObjTable").EnumerateObject()
            .Select(row => row.Value.GetProperty("blockId").GetUInt64()).Distinct().ToArray();
        var player = new Player(1, fixture.Data);

        var items = player.GetCollections(blocks, skipDynamic: true, DateTimeOffset.UtcNow);
        var response = new SCCollectionGetList { Result = 0, ItemList = { items } };
        // Include every quest placement, even though normal play activates only a subset.
        response.ItemList.AddRange(fixture.Data.Collections.TaskCollections.Select(task => player.CollectionData(task.Id)!));
        var package = new CSMsgPkg {
            Head = new CSMsgHead { Version = 1, Cmd = (uint)EClientServerCmds.ScCollectionGetList, GameId = 1 },
            Body = response.ToByteString()
        };

        Assert.Equal(fixture.Data.Collections.WorldObjectCount, items.Count);
        Assert.Equal(items.Count, items.Select(item => item.UniqId).Distinct().Count());
        Assert.True(package.CalculateSize() <= MaximumApplicationFrameLength);
        Assert.All(items, item => {
            Assert.True(Enum.IsDefined(item.Status));
            Assert.Null(item.Location);
            Assert.Equal(0u, item.CfgId);
        });
    }

    [Fact]
    public void TaskSnapshotKeepsPlacementData()
    {
        const ulong taskObject = 410040002;
        const ulong mapId = 100001001001;
        var player = new Player(1, fixture.Data);
        player.Map.Load(mapId, 0, [], [], (0, 0, 0));
        player.Tasks.Load([(1u, 41004u, 41004007ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        var items = player.GetCollections([mapId], skipDynamic: false, DateTimeOffset.UtcNow);

        var item = Assert.Single(items, entry => entry.UniqId == taskObject);
        Assert.Equal(3002u, item.CfgId);
        Assert.NotNull(item.Location);
        Assert.NotNull(item.Rotation);
        Assert.Equal(EnmCollectionFromType.EcollectFromTask, item.FromType);
        Assert.DoesNotContain(player.GetCollections([205001001001], skipDynamic: false, DateTimeOffset.UtcNow),
            entry => entry.UniqId == taskObject);
    }
}
