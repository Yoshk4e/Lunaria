using System.Globalization;
using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class PlacedPuzzleTests(QuestGameplayFixture fixture)
{
    private const ulong Region = 100001001002;
    private const int PuzzleStateTarget = 33;

    private Player InRegion()
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(Region, 0, [], [], (0, 0, 0));
        return player;
    }

    private static InteractStateData Solved(ulong puzzle) =>
        new() { Type = (uint)InteractionKind.Puzzle, InstId = puzzle, State = (uint)PuzzlePersistState.Finish };

    [Fact]
    public void SolvedPuzzleIsConfirmedAndSaved()
    {
        var solved = Solved(11121008);
        var player = InRegion();

        var reply = player.UpdateInteraction(solved);

        Assert.Equal(0, reply.Result);
        Assert.Equal(solved, reply.InteractState);

        var restored = InRegion();
        restored.Interactions.Load(player.Interactions.Save);
        Assert.Contains(solved, restored.Interactions.Query().InteractStates);
        Assert.Equal(0, restored.DeleteInteraction(solved.Type, solved.InstId).Result);
    }

    [Fact]
    public void EveryPlacedPuzzleOfASideQuestIsAccepted()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "P_TaskActions_POIQuest.json")));
        var puzzles = table.RootElement.EnumerateObject().Single().Value.EnumerateObject().Select(row => row.Value)
            .Where(row => row.TryGetProperty("targetType", out var target) && target.GetInt32() == PuzzleStateTarget)
            .Select(row => ulong.Parse(row.GetProperty("clientParam1").GetString()!, CultureInfo.InvariantCulture)).Distinct().ToArray();

        Assert.True(puzzles.Length > 100);
        Assert.All(puzzles, id => Assert.True(fixture.Data.Interactions.Valid(InteractionKind.Puzzle, id, (uint)PuzzlePersistState.Finish)));
    }

    [Fact]
    public void ImpossibleReportsAreStillRefused()
    {
        var player = InRegion();
        var unknownState = Solved(11121008);
        unknownState.State = 7;

        Assert.NotEqual(0, player.UpdateInteraction(Solved(0)).Result);
        Assert.NotEqual(0, player.UpdateInteraction(unknownState).Result);
        // A listed puzzle of another world keeps its map check.
        Assert.NotEqual(0, player.UpdateInteraction(Solved(1001)).Result);
        Assert.Empty(player.Interactions.Save.Entries);
    }
}
