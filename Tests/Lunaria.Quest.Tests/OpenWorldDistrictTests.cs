using Lunaria.Game.Player;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client reports the district it walks in with CS_LOCATION_SYNC; no map loads between two of them.</summary>
[Collection("quest-gameplay")]
public sealed class OpenWorldDistrictTests(QuestGameplayFixture fixture)
{
    private const ulong Loaded = 100001004001;
    private const ulong Walked = 100001001001;
    private const ulong OtherLevel = 205001001001;
    private const ulong OtherWorldSameLevel = 211001001001;
    private const ulong Savepoint = 12020016;

    private Player Entered(bool finish = true)
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(Loaded, Savepoint, [Savepoint], [], (1, 2, 3));
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        if (finish) Assert.Equal(0, player.Map.FinishEnter());
        return player;
    }

    private Task Sync(Player player, ulong mapId) => new HandleLocationSync(NullLogger<HandleLocationSync>.Instance).OnPacket(
        new NetContext(player, null!, null!, null!, fixture.Data, null!),
        new CSLocationSync { MapId = mapId, Location = new Vector3Int { X = 10, Y = 20, Z = 30 } });

    [Fact]
    public async Task WalkingToAnotherDistrictChangesTheMap()
    {
        var player = Entered();

        await Sync(player, Walked);

        Assert.Equal(Walked, player.Map.MapId);
        Assert.Equal((10, 20, 30), player.Map.Position);
        Assert.Equal((Walked, Savepoint), player.Map.RebornPoint());
    }

    [Theory]
    [InlineData(0ul)]
    [InlineData(1ul)]
    [InlineData(OtherLevel)]
    [InlineData(OtherWorldSameLevel)]
    public async Task AMapThatNeedsLoadingIsNotFollowed(ulong reported)
    {
        var player = Entered();

        await Sync(player, reported);

        Assert.Equal(Loaded, player.Map.MapId);
        Assert.Equal((10, 20, 30), player.Map.Position);
    }

    [Fact]
    public async Task ReportsDuringLoadingAreIgnored()
    {
        var player = Entered(finish: false);

        await Sync(player, Walked);

        Assert.Equal(Loaded, player.Map.MapId);
    }

    [Fact]
    public async Task AQuestTeamFollowsThePlayerThroughTheDistricts()
    {
        var player = Entered();
        player.Tasks.Load([(1u, 11002u, 11002024ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.GrantStarterState();
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 1100216, SrcExt = 1 }));

        await Sync(player, Walked);
        player.ReconcileTemporaryTeam();

        Assert.Equal(1100216ul, player.ActiveTemporaryTeam?.Source);
    }
}
