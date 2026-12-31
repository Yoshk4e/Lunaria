using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CollectionLookupTests(QuestGameplayFixture fixture)
{
    private const uint Chest = 910001;
    private const uint FirstCollection = 910002;
    private const uint SecondCollection = 910003;
    private const uint EmptyPoolChest = 910004;
    private const uint MissingPoolChest = 910005;
    private const uint Material = 11201003;
    private const uint ChestPool = 10;
    private const uint FirstDrop = uint.MaxValue - 10;
    private const ulong Unlock = 77;

    private CollectionAssets Catalog() => new(
        collections: new Dictionary<string, PCollectionTable> {
            ["chest"] = new() { Id = Chest, CollectionDropId = ChestPool, DropId = [FirstDrop] },
            ["first"] = new() { Id = FirstCollection, DropId = [FirstDrop + 1] },
            ["second"] = new() { Id = SecondCollection, DropId = [FirstDrop + 2] },
            ["empty"] = new() { Id = EmptyPoolChest, CollectionDropId = 20 },
            ["missing"] = new() { Id = MissingPoolChest, CollectionDropId = 30 }
        },
        spawns: new Dictionary<string, PCollectionDropTable> {
            ["last group"] = new() { Id = 30, CollectionDropId = ChestPool, GroupId = 2, CollectionId = SecondCollection, Weight = 1 },
            ["second row"] = new() { Id = 20, CollectionDropId = ChestPool, GroupId = 1, CollectionId = SecondCollection, Weight = 1 },
            ["first row"] = new() { Id = 10, CollectionDropId = ChestPool, GroupId = 1, CollectionId = FirstCollection, Weight = 1 },
            ["no collection"] = new() { Id = 40, CollectionDropId = ChestPool, GroupId = 1, Weight = 1 },
            ["no weight"] = new() { Id = 50, CollectionDropId = ChestPool, GroupId = 1, CollectionId = SecondCollection },
            ["empty group"] = new() { Id = 60, CollectionDropId = 20, GroupId = 1, Weight = 1 },
            ["unrelated"] = new() { Id = 70, CollectionDropId = 99, GroupId = 1, CollectionId = FirstCollection, Weight = 1 }
        },
        worldObjects: new Dictionary<string, PWorldCollectObjTable> {
            ["battle"] = new() { Id = 30, TemplateId = Chest, CollectUnlockType = CollectUnlockType.BattleWin, UnlockParam = [Unlock] },
            ["second lock"] = new() { Id = 20, TemplateId = Chest, CollectUnlockType = CollectUnlockType.LockPicking, UnlockParam = [Unlock, Unlock, 88] },
            ["first lock"] = new() { Id = 10, TemplateId = Chest, CollectUnlockType = CollectUnlockType.LockPicking, UnlockParam = [Unlock] },
            ["unknown template"] = new() { Id = 40, TemplateId = uint.MaxValue, CollectUnlockType = CollectUnlockType.LockPicking, UnlockParam = [Unlock] }
        },
        taskObjects: [],
        drops: [
            new PDropTableSystem { Id = FirstDrop, FixedDrop = [$"{Material}=1"] },
            new PDropTableSystem { Id = FirstDrop + 1, FixedDrop = [$"{Material}=2"] },
            new PDropTableSystem { Id = FirstDrop + 2, FixedDrop = [$"{Material}=3"] }
        ],
        items: fixture.Data.Items,
        limits: fixture.Data.Limits,
        serverDrops: fixture.Data.DropTable);

    [Theory]
    [InlineData(0, 2u)]
    [InlineData(1, 3u)]
    public void DrawsKeepGroupOrderAndWeightBoundaries(long roll, uint selectedCount)
    {
        var random = new FirstRoll(roll);

        var rewards = Catalog().Rewards(Chest, random);

        Assert.Equal([new ItemGrant(Material, 1), new ItemGrant(Material, selectedCount), new ItemGrant(Material, 3)], rewards);
        Assert.Equal([2L, 1L], random.Bounds);
    }

    [Theory]
    [InlineData(EmptyPoolChest)]
    [InlineData(MissingPoolChest)]
    [InlineData(uint.MaxValue)]
    public void UnresolvedPoolsStillGiveNoRewards(uint chest)
    {
        var catalog = Catalog();

        Assert.False(catalog.CanResolveRewards(chest));
        Assert.Empty(catalog.Rewards(chest, new Random(1)));
    }

    [Fact]
    public void SpawnEntriesKeepRowOrderAndExcludeZeroes()
    {
        Assert.Equal([new CollectionSpawnEntry(FirstCollection, 1), new CollectionSpawnEntry(SecondCollection, 1)],
            Catalog().SpawnGroup(ChestPool, 1));
    }

    [Fact]
    public void LockedObjectsKeepTypesAndSortedUniqueIds()
    {
        var catalog = Catalog();

        Assert.Equal([10ul, 20ul], catalog.LockedObjects(CollectUnlockType.LockPicking, Unlock).Select(row => row.Id));
        Assert.Equal([30ul], catalog.LockedObjects(CollectUnlockType.BattleWin, Unlock).Select(row => row.Id));
        Assert.Equal([20ul], catalog.LockedObjects(CollectUnlockType.LockPicking, 88).Select(row => row.Id));
        Assert.Empty(catalog.LockedObjects(CollectUnlockType.TaskStepFinish, Unlock));
    }

    [Fact]
    public void CachedListsCannotBeChangedByCallers()
    {
        var catalog = Catalog();
        var group = catalog.SpawnGroup(ChestPool, 1);
        var locked = catalog.LockedObjects(CollectUnlockType.LockPicking, Unlock);

        Assert.Same(group, catalog.SpawnGroup(ChestPool, 1));
        Assert.Same(locked, catalog.LockedObjects(CollectUnlockType.LockPicking, Unlock));
        Assert.Throws<NotSupportedException>(() => ((IList<CollectionSpawnEntry>)group).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PWorldCollectObjTable>)locked).Clear());
    }

    private sealed class FirstRoll(long first) : Random
    {
        public List<long> Bounds { get; } = [];

        public override long NextInt64(long maxValue)
        {
            Bounds.Add(maxValue);
            return Bounds.Count == 1 ? first : 0;
        }
    }
}
