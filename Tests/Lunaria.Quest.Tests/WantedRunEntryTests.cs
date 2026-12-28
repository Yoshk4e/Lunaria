using Lunaria.Game.Player;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Client 1.0.1 sends the requests of a run without its entry and waits on the loading screen for the answer.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRunEntryTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10101;
    private const ulong HotelMap = 232001001001;
    private const ulong OpenWorld = 100001001001;

    private Player InRun()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        return player;
    }

    private Task<SCWantedInsideData> InsideData(Player player, uint wantedId) => new HandleWantedInsideData().OnPacket(
        new NetContext(player, null!, null!, null!, fixture.Data, null!), new CSWantedInsideData { WantedId = wantedId });

    [Fact]
    public async Task InsideDataAnswersARequestWithoutEntry()
    {
        var reply = await InsideData(InRun(), 0);

        Assert.Equal(0, reply.Result);
        Assert.Equal(Entry, reply.WantedId);
        Assert.Equal(1u, reply.StepData.Step);
    }

    [Fact]
    public async Task InsideDataRefusesAnotherEntryAndAMissingRun()
    {
        Assert.Equal((int)EnmTextCode.EnmTextWantedNotInWanted, (await InsideData(InRun(), Entry + 1)).Result);
        Assert.Equal((int)EnmTextCode.EnmTextWantedNotInWanted, (await InsideData(new Player(1, fixture.Data), 0)).Result);
    }

    [Fact]
    public void AwardsAreChosenWithoutEntryOrAwardUid()
    {
        var player = InRun();
        Assert.True(player.Wanted.OnBattleEnded(true).Completed);
        var offered = player.Wanted.CaptureRun()!.Current.Awards.Where(award => !award.Chosen).ToArray();
        Assert.NotEmpty(offered);

        foreach (var award in offered)
            Assert.Equal(0, player.ChooseWantedAward(0, award.AwardId, 0, award.Options[0], 0).Result);

        Assert.All(player.Wanted.CaptureRun()!.Current.Awards, award => Assert.True(award.Chosen));
        Assert.NotEqual(0, player.ChooseWantedAward(0, offered[0].AwardId, 0, offered[0].Options[0], 0).Result);
    }

    [Fact]
    public void TheRunArrivesInTheRoomOfItsEvent()
    {
        var player = InRun();
        var entrance = fixture.Data.Wanted.RoomEntrance(HotelMap, player.Wanted.CurrentEventId)!;

        Assert.Equal(0, player.EnterMap(HotelMap, 0).Code);

        var position = player.Map.SpawnPosition();
        Assert.Equal((entrance.X, entrance.Y, entrance.Z), (position.X, position.Y, position.Z));
        Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
    }

    [Fact]
    public void OtherMapsKeepTheirOwnArrival()
    {
        var player = InRun();

        Assert.Equal(0, player.EnterMap(OpenWorld, 0).Code);

        Assert.Null(player.Map.ArrivedSpawn);
    }

    [Fact]
    public void EveryEventRoomHasAnEntrance() => Assert.All(
        fixture.Data.Wanted.EventsOfType(1), row => Assert.NotNull(fixture.Data.Wanted.RoomEntrance(HotelMap, row.Id)));
}
