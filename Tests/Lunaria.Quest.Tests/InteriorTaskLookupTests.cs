using System.Text.Json;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class InteriorTaskLookupTests(QuestGameplayFixture fixture)
{
    private readonly PHouseInteriorTaskTable[] _tasks = ReadTable<PHouseInteriorTaskTable>(fixture.AssetsPath, "P_HouseInteriorTaskTable");
    private readonly PHouseInteriorChapterTable[] _chapters = ReadTable<PHouseInteriorChapterTable>(fixture.AssetsPath, "P_HouseInteriorChapterTable");
    private InteriorTaskAssets Assets => fixture.Data.InteriorTasks;

    private static T[] ReadTable<T>(string assetsPath, string name) =>
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, T>>>(
            File.ReadAllText(Path.Combine(assetsPath, "tables", name + ".json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })![name].Values.ToArray();

    [Fact]
    public void CatalogsKeepTheirSortedRows()
    {
        Assert.NotEmpty(_tasks);
        Assert.NotEmpty(_chapters);
        Assert.Equal(_tasks.OrderBy(row => row.Id).Select(row => row.Id), Assets.Tasks.Select(row => row.Id));
        Assert.Equal(_chapters.OrderBy(row => row.ChapterId).Select(row => row.ChapterId), Assets.Chapters.Select(row => row.ChapterId));
        Assert.All(Assets.Tasks, row => Assert.Same(row, Assets.Task(row.Id)));
        Assert.All(Assets.Chapters, row => Assert.Same(row, Assets.Chapter(row.ChapterId)));
    }

    [Fact]
    public void ChapterIndexKeepsTaskMembershipAndOrder()
    {
        foreach (var chapter in _chapters)
        {
            var expected = _tasks.Where(row => row.ChapterId == chapter.ChapterId).OrderBy(row => row.Id).Select(row => row.Id);

            Assert.Equal(expected, Assets.TasksForChapter(chapter.ChapterId).Select(row => row.Id));
        }
    }

    [Fact]
    public void ChapterIndexUsesGameplayChapterIds()
    {
        var chapter = Assets.Chapters.First(row => row.Id != row.ChapterId);

        Assert.NotEmpty(Assets.TasksForChapter(chapter.ChapterId));
        Assert.Empty(Assets.TasksForChapter(chapter.Id));
        Assert.Empty(Assets.TasksForChapter(uint.MaxValue));
    }

    [Fact]
    public void CatalogListsAreCachedAndReadOnly()
    {
        var chapter = Assets.Chapters.First().ChapterId;
        var tasks = Assets.TasksForChapter(chapter);

        Assert.Same(Assets.Tasks, Assets.Tasks);
        Assert.Same(Assets.Chapters, Assets.Chapters);
        Assert.Same(tasks, Assets.TasksForChapter(chapter));
        Assert.Throws<NotSupportedException>(() => ((IList<PHouseInteriorTaskTable>)Assets.Tasks).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PHouseInteriorChapterTable>)Assets.Chapters).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<PHouseInteriorTaskTable>)tasks).Clear());
    }

    [Fact]
    public void QueriesKeepTaskAndChapterOrdering()
    {
        var reply = new InteriorTaskManager(Assets).Query();

        Assert.Equal(_tasks.OrderBy(row => row.Id).Select(row => row.Id), reply.TaskList.Select(row => row.TaskId));
        Assert.Equal(_chapters.OrderBy(row => row.ChapterId).Select(row => row.ChapterId), reply.ChapterList.Select(row => row.TaskId));
    }

    [Fact]
    public void ChapterProgressCountsClaimsNotCompletions()
    {
        var manager = new InteriorTaskManager(Assets);
        manager.Refresh((_, _) => ulong.MaxValue);

        Assert.All(Assets.Chapters, row => Assert.Equal(0u, manager.ChapterData(row.ChapterId).Progress));
        Assert.Equal(Assets.Tasks.Select(row => row.Id), manager.ClaimTasks());

        foreach (var chapter in Assets.Chapters)
        {
            var data = manager.ChapterData(chapter.ChapterId);
            Assert.Equal((uint)Assets.TasksForChapter(chapter.ChapterId).Count, data.Progress);
            Assert.True(data.IsFinished);
            Assert.False(data.HasClaimed);
        }
        Assert.Empty(manager.ClaimTasks());
    }

    private InteriorTaskSave ClaimedTasks(uint chapter) => new() {
        Tasks = Assets.TasksForChapter(chapter).Select(row => new InteriorTaskState(row.Id, checked((uint)row.NeedCount), true)).ToArray()
    };

    [Fact]
    public void ChapterProgressStaysWithinItsChapter()
    {
        var chapter = Assets.Chapters.First();
        var manager = new InteriorTaskManager(Assets);
        manager.Load(ClaimedTasks(chapter.ChapterId));

        Assert.True(manager.ChapterData(chapter.ChapterId).IsFinished);
        Assert.All(Assets.Chapters.Where(row => row.ChapterId != chapter.ChapterId),
            row => Assert.Equal(0u, manager.ChapterData(row.ChapterId).Progress));
        manager.Load(new InteriorTaskSave());

        Assert.Equal(0u, manager.ChapterData(chapter.ChapterId).Progress);
    }

    [Fact]
    public void ChapterClaimsRemainLiveAcrossReloads()
    {
        var chapter = Assets.Chapters.First();
        var manager = new InteriorTaskManager(Assets);
        Assert.Equal((int)EnmTextCode.EnmTextInteriorChapterProgressNotEnough,
            manager.CheckChapterClaim(chapter.ChapterId, chapter.FinishTaskCount));
        manager.Load(ClaimedTasks(chapter.ChapterId));
        Assert.Equal(0, manager.CheckChapterClaim(chapter.ChapterId, chapter.FinishTaskCount));
        manager.ClaimChapter(chapter.ChapterId);
        var restored = new InteriorTaskManager(Assets);
        restored.Load(manager.Save);

        Assert.True(restored.ChapterData(chapter.ChapterId).HasClaimed);
        Assert.Equal((int)EnmTextCode.EnmTextInteriorChapterAlreadyClaimed,
            restored.CheckChapterClaim(chapter.ChapterId, chapter.FinishTaskCount));
    }
}
