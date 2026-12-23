using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StarterMapTests(QuestGameplayFixture fixture)
{
    private const ulong OpeningMap = 211001001001;

    [Fact]
    public void FreshRoleStartsOnOpeningQuestMap()
    {
        var player = new Player(1, fixture.Data);
        var first = fixture.Data.Tasks.FirstStep(TaskAssets.QuestMain, TaskAssets.OpeningTaskId);
        var action = fixture.Data.Tasks.Action(TaskAssets.QuestMain,
            fixture.Data.Tasks.Actions(TaskAssets.QuestMain, first).First())!;
        Assert.Equal(OpeningMap, player.Map.MapId);
        Assert.Equal(action.MapId, fixture.Data.Maps.Map(player.Map.MapId)!.WorldId);
        Assert.Equal(fixture.Data.Maps.SpawnPos(OpeningMap), player.Map.Position);
        Assert.Equal(OpeningMap, fixture.Data.Starter.FallbackMap);
    }
}
