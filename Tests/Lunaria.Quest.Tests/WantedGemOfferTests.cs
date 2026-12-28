using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Every offer notice opens a screen that only a transformation closes, so an empty one locks the player in it.</summary>
[Collection("quest-gameplay")]
public sealed class WantedGemOfferTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;

    private Player InRun()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        player.DrainGameplayChanges();
        return player;
    }

    private static IMessage[] Offers(IEnumerable<IMessage> messages) =>
        messages.Where(message => message is SCWantedGemEvolveNtf or SCWantedGemMergeNtf).ToArray();

    [Fact]
    public void ARunWithoutGemsOffersNoTransformation() => Assert.Empty(InRun().WantedGemOffers());

    [Fact]
    public void OtherResourceChangesOpenNoTransformation()
    {
        var player = InRun();
        Assert.True(player.Wanted.OnBattleEnded(true).Completed);
        var offered = player.Wanted.CaptureRun()!.Current.Awards.First(award => !award.Chosen);

        Assert.Equal(0, player.ChooseWantedAward(Entry, offered.AwardId, offered.Uid, offered.Options[0], 0).Result);

        Assert.Empty(Offers(player.DrainGameplayChanges()));
    }

    [Fact]
    public void AnAvailableTransformationIsOfferedOnce()
    {
        var player = InRun();
        var run = player.Wanted.CaptureRun()!;
        var pool = fixture.Data.WantedGems.Pool(fixture.Data.Wanted.Entry(Entry)!.WpGemGroup).Select(row => row.GemId).ToHashSet();
        var recipe = fixture.Data.WantedGems.Recipes.First(gem => gem.ModeType == WantedGemForm.Reshaped && pool.Contains(gem.Id)
            && gem.LockType == 0);
        var source = recipe.GemSource.Single();
        var step = fixture.Data.Policy.Wanted.Gems.ReshapeFromStep;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, step).First();
        var room = process.Pool.SelectMany(pool => fixture.Data.WantedEventPools.Entries(pool)).First().EventId;
        player.Wanted.Load([], run with {
            Step = step,
            Current = run.Current with { ProcessId = process.Id, EventId = room, EventDone = true, Awards = [] },
            Gems = new WantedGemRun {
                Characters = recipe.TeamLimitParam.ToArray(),
                Inventory = new Dictionary<uint, uint> { [source] = fixture.Data.WantedGems.Get(source)!.GemLevelMax }
            }
        });

        var offer = Assert.IsType<SCWantedGemEvolveNtf>(Assert.Single(player.WantedGemOffers()));
        Assert.Equal(0, player.EvolveWantedGem(offer.EvolveList.Single(row => row.TargetGemId == recipe.Id)).Result);

        Assert.Empty(Offers(player.DrainGameplayChanges()));
    }
}
