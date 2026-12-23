using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[CollectionDefinition("quest-gameplay", DisableParallelization = true)]
public sealed class QuestGameplayCollection : ICollectionFixture<QuestGameplayFixture>;

public sealed class QuestGameplayFixture
{
    public QuestGameplayFixture()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "assets", "tables")))
            directory = directory.Parent;
        var root = directory?.FullName ?? throw new DirectoryNotFoundException("Bundled assets/tables not found");
        Data = new GameData(Path.Combine(root, "assets"));
        Data.StartAsync(default).GetAwaiter().GetResult();
    }

    public GameData Data { get; }
}
