using System.Text.Json;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class DropPackContentTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void AMainQuestRewardMatchesTheClientTable()
    {
        ItemGrant[] expected = [new(770004, 400), new(770002, 50), new(1, 40000), new(11201003, 5), new(12240001, 5), new(11801001, 1)];

        Assert.Equal(expected, fixture.Data.DropTable.Roll(600012, new Random(1)));
    }

    [Fact]
    public void EveryPackFullyListedByTheClientPaysThatContent()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_DropTable_System.json")));
        var packs = table.RootElement.GetProperty("P_DropTable_System").EnumerateObject().Select(row => row.Value)
            .Where(row => row.TryGetProperty("fixedDrop", out var drop) && drop.GetArrayLength() > 0
                          && !row.TryGetProperty("subDrops", out _) && !row.TryGetProperty("dropGroupId", out _)).ToArray();
        Assert.NotEmpty(packs);

        foreach (var pack in packs)
        {
            var listed = pack.GetProperty("fixedDrop").EnumerateArray().Select(entry => entry.GetString()!.Split('='))
                .Select(parts => new ItemGrant(uint.Parse(parts[0]), uint.Parse(parts[1])))
                .Where(grant => fixture.Data.Items.Exists(grant.ItemId) && grant.Count > 0).ToArray();
            Assert.Equal(listed, fixture.Data.DropTable.Roll(pack.GetProperty("id").GetUInt32(), new Random(1)));
        }
    }

    // The client shows "item=0" when the amount varies and the real amount otherwise.
    [Fact]
    public void EveryRolledPackPaysTheAmountsTheClientShows()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_DropTable_System.json")));
        var compared = 0;

        foreach (var pack in table.RootElement.GetProperty("P_DropTable_System").EnumerateObject().Select(row => row.Value))
        {
            if (pack.TryGetProperty("fixedDrop", out var drop) && drop.GetArrayLength() > 0 || !pack.TryGetProperty("rewardShow", out var show))
                continue;

            var paid = fixture.Data.DropTable.Roll(pack.GetProperty("id").GetUInt32(), new Random(1));
            foreach (var parts in show.EnumerateArray().Select(entry => entry.GetString()!.Split('=')))
            {
                var amounts = paid.Where(grant => grant.ItemId == uint.Parse(parts[0])).Select(grant => grant.Count).ToArray();
                if (parts[1] == "0" || amounts.Length == 0) continue;
                Assert.Equal([uint.Parse(parts[1])], amounts);
                compared++;
            }
        }

        Assert.True(compared > 100);
    }
}
