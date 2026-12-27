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
        AssetsPath = Path.Combine(root, "assets");
        Data = new GameData(AssetsPath);
        Data.StartAsync(default).GetAwaiter().GetResult();
        UseCheckout(ChargeCheckout.BindDiamond);
    }

    /// <summary>Tests choose their checkout, whatever the local gameplay policy says.</summary>
    public void UseCheckout(ChargeCheckout checkout) =>
        typeof(ChargeAssets).GetProperty(nameof(ChargeAssets.IsFree))!.SetValue(Data.Charge, checkout == ChargeCheckout.Free);

    public GameData Data { get; }
    public string AssetsPath { get; }
}
