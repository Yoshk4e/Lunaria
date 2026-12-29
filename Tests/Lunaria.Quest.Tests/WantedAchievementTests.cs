using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedAchievementTests(QuestGameplayFixture fixture)
{
    private const uint HotelEntry = 10101;
    private const uint CatalystRunGoal = 30102;
    private const uint FirstCatalystRunGoal = 30101;
    private const uint HotelMembership = 1;
    private const uint HalfMembershipGoal = 30106;
    private const uint FullMembershipGoal = 30105;

    [Fact]
    public void CatalystGoalCountsEachRunOnceAfterReload()
    {
        var player = new Player(1, fixture.Data);
        var gems = CatalystIds(9);
        StartRunWithOffers(player, gems[..7], new(gems[0], 2, false, 2), new(gems[7], 1, false, 1), new(gems[8], 1, false, 1));

        ChooseCatalyst(player, gems[0]);
        Assert.Equal(0UL, Progress(player, CatalystRunGoal));
        ChooseCatalyst(player, gems[7]);
        Assert.Contains(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            completed => completed.AchievementId == FirstCatalystRunGoal);
        Assert.Equal(1UL, Progress(player, CatalystRunGoal));
        Assert.Equal(0, player.LeaveWanted());

        var restored = Reload(player);
        Assert.True(restored.Wanted.Suspended);
        Assert.Equal(1UL, Progress(restored, CatalystRunGoal));
        restored.Wanted.Suspend(false);
        ChooseCatalyst(restored, gems[8]);
        Assert.Equal(1UL, Progress(restored, CatalystRunGoal));

        Assert.Equal(0, restored.Wanted.Over().Result);
        StartRunWithOffers(restored, gems[..7], new WantedGemOffer(gems[7], 1, false, 1));
        ChooseCatalyst(restored, gems[7]);
        Assert.Equal(2UL, Progress(restored, CatalystRunGoal));
    }

    [Fact]
    public void CatalystGoalIncludesConsumedCatalysts()
    {
        var player = new Player(1, fixture.Data);
        var gems = CatalystIds(8);
        StartRunWithOffers(player, gems[..7]);
        var run = player.Wanted.CaptureRun()!;
        // The eighth ID survives in Maxed after it was consumed in a transformation.
        player.Wanted.Load([], run with { Gems = run.Gems! with { Maxed = [gems[0], gems[7]] } });

        Assert.Equal(1UL, Progress(player, CatalystRunGoal));
    }

    [Fact]
    public void MembershipGoalsCountActivatedNodes()
    {
        var player = new Player(1, fixture.Data);
        var assets = fixture.Data.WantedProgress;
        var nodes = assets.Nodes.Where(node => node.TreeId == HotelMembership).Select(node => node.Id).ToArray();
        var half = nodes.Length / 2;
        player.Wanted.Load([(HotelEntry, 1u)]);
        player.Wanted.LoadProgress(new() { Memberships = [new(HotelMembership, assets.UsedPoints(nodes), [])] });

        for (var activated = 0; activated < half - 1; activated++) ActivateNextNode(player, nodes);
        Assert.Equal((ulong)(half - 1), Progress(player, HalfMembershipGoal));
        ActivateNextNode(player, nodes);
        Assert.Contains(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            completed => completed.AchievementId == HalfMembershipGoal);

        for (var activated = half; activated < nodes.Length; activated++) ActivateNextNode(player, nodes);
        Assert.Contains(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            completed => completed.AchievementId == FullMembershipGoal);
    }

    private uint[] CatalystIds(int count) => fixture.Data.WantedGems.Pool(fixture.Data.Wanted.Entry(HotelEntry)!.WpGemGroup)
        .Select(row => row.GemId).Distinct().Where(id => fixture.Data.WantedGems.Get(id)!.GemLevelMax >= 2).Take(count).ToArray();

    private static void StartRunWithOffers(Player player, IReadOnlyList<uint> held, params WantedGemOffer[] offers)
    {
        const uint protagonist = 1001;
        player.Wanted.Enter(HotelEntry, [protagonist]);
        var run = player.Wanted.CaptureRun()!;
        var awards = offers.Select((gem, index) => new WantedStepAward((uint)index + 1, player.Guid.Next(),
            (uint)EWantedAwardType.AddGemSelect, [gem.Id], Chosen: false) { Gems = [gem] }).ToArray();
        player.Wanted.Load([], run with {
            Gems = run.Gems! with { Inventory = held.ToDictionary(id => id, _ => 1u) },
            Current = run.Current with { EventDone = true, Awards = awards }
        });
    }

    private static void ChooseCatalyst(Player player, uint gem)
    {
        var award = player.Wanted.CaptureRun()!.Current.Awards.Single(row => row.Options.Contains(gem));
        Assert.Equal(0, player.ChooseWantedAward(HotelEntry, award.AwardId, award.Uid, gem, 0).Result);
    }

    private static void ActivateNextNode(Player player, IEnumerable<uint> nodes) =>
        Assert.Equal(0, player.ActivateWantedTalent(nodes.First(node => player.Wanted.CheckActivateTalent(node) == 0)).Result);

    private Player Reload(Player player)
    {
        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));
        return restored;
    }

    private static ulong Progress(Player player, uint achievement) =>
        Assert.Single(player.AchievementData().AchievementList, row => row.AchievementId == achievement).Progress;
}
