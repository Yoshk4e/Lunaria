using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MemoryCatalogLookupTests(QuestGameplayFixture fixture)
{
    private const uint Book = 21700007, BookEntry = 1020001;
    private const uint GossipEntry = 1030001;
    private const uint SubmissionItem = 21800001, District = 1001;
    private MemoryAssets Assets => fixture.Data.Memories;

    [Fact]
    public void BooksUnlockOnceAcrossRepeatedAcquisitions()
    {
        var manager = new MemoryManager(Assets);

        Assert.Equal([BookEntry], manager.RecordAcquired([Book, Book]));
        Assert.Empty(manager.RecordAcquired([Book]));
        Assert.Equal([Book], manager.Save.AcquiredContent);
        Assert.Equal([BookEntry], manager.Save.UnlockedEntries);
    }

    [Fact]
    public void GossipAndUnknownIdsAreNotAcquisitionItems()
    {
        var manager = new MemoryManager(Assets);

        Assert.Empty(manager.RecordAcquired([GossipEntry, uint.MaxValue]));
        Assert.Empty(manager.Save.AcquiredContent);
        Assert.Empty(Assets.EntriesForAcquiredContent(GossipEntry));
        Assert.Empty(Assets.EntriesForAcquiredContent(uint.MaxValue));
    }

    [Fact]
    public void ReconciliationIncludesPreviouslyAcquiredItems()
    {
        var manager = new MemoryManager(Assets);
        manager.Load(new MemorySave { AcquiredContent = [Book] });

        Assert.Equal([BookEntry], manager.RecordAcquired([]));
        Assert.Equal(EnmCompendiumUnlockState.EnmCusUnlocked, manager.EntryState(BookEntry));
    }

    [Fact]
    public void CollectedCountsUseTheCompendiumCategory()
    {
        var manager = new MemoryManager(Assets);
        manager.RecordAcquired([Book]);

        Assert.Contains(BookEntry, Assets.EntriesOfKind(CompendiumKind.Book));
        Assert.Equal(1u, manager.Collected(CompendiumKind.Book));
        Assert.Equal(0u, manager.Collected(CompendiumKind.Gossip));
    }

    [Fact]
    public void SaveValidationRejectsNonAcquirableContent()
    {
        var manager = new MemoryManager(Assets);

        Assert.Throws<InvalidDataException>(() => manager.Load(new MemorySave { AcquiredContent = [GossipEntry] }));
        Assert.Throws<InvalidDataException>(() => manager.Load(new MemorySave { AcquiredContent = [uint.MaxValue] }));
    }

    [Fact]
    public void EmptyCategoriesStillRemainKnown()
    {
        Assert.True(Assets.HasType(CompendiumKind.Equipment));
        Assert.Empty(Assets.EntriesOfKind(CompendiumKind.Equipment));
        Assert.Empty(Assets.Awards(CompendiumKind.Equipment));
        Assert.False(Assets.HasType((CompendiumKind)int.MaxValue));
    }

    [Fact]
    public void SubmissionItemsAndLevelLimitsStaySeparate()
    {
        Assert.True(Assets.IsSubmissionItem(SubmissionItem));
        Assert.False(Assets.IsSubmissionItem(Book));
        Assert.True(Assets.IsBook(Book));
        Assert.False(Assets.IsBook(SubmissionItem));
        Assert.Equal(10u, Assets.MaxLevel(District));
        Assert.Equal(0u, Assets.MaxLevel(uint.MaxValue));
    }

    [Fact]
    public void SubmissionItemsStillSendObtainNotifications()
    {
        var player = new Player(1, fixture.Data);
        var delivery = player.GrantRewards([new ItemGrant(SubmissionItem, 3)], EnmItemReason.EnmItemChangeMail);
        Assert.Empty(delivery.Undelivered);

        var notification = Assert.Single(player.DrainGameplayChanges().OfType<SCUrbanMemoryObtainItemNtf>());
        Assert.Equal(SubmissionItem, notification.ItemId);
        Assert.Equal(3u, notification.Count);
    }
}
