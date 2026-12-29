using System.Globalization;
using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class PointRangeTests(QuestGameplayFixture fixture)
{
    private const ulong CityMap = 100001001001;
    private const ulong HotelMap = 232001001001;
    private const uint HotelPointEvent = 407006;
    private const uint HotelPointCondition = 407001006;
    private const uint PointRangeType = (uint)GlobalEventSub.PointRange;
    private const int InvalidEvent = (int)EnmTextCode.EnmTextAchievementInvalidEvent;

    [Theory]
    [InlineData(407006u, 407001006u)]
    [InlineData(407007u, 407001007u)]
    [InlineData(407008u, 407001008u)]
    [InlineData(407009u, 407001009u)]
    [InlineData(407010u, 415009101u)]
    [InlineData(407017u, 415009101u)]
    [InlineData(407018u, 415009101u)]
    [InlineData(501002u, 501002101u)]
    [InlineData(501003u, 501003101u)]
    public async Task InRangeReportUnlocksItsCondition(uint eventId, uint conditionId)
    {
        var point = fixture.Data.Unlocks.PointRange(eventId)!;
        var context = Enter(point.MapId);
        context.Player.UnlockData();
        await Sync(context, point.MapId, (int)point.X, (int)point.Y, (int)point.Z);

        Assert.Equal(0, await Report(context, eventId));

        Assert.True(context.Player.IsGlobalConditionMet(conditionId));
        Assert.Contains(context.Player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(conditionId));
    }

    [Fact]
    public async Task EachSnapshotCountsOnceAcrossSubregions()
    {
        const uint eventId = 501001;
        const uint conditionId = 501001;
        var context = Enter(CityMap);

        for (var snapshot = 0; snapshot < 3; snapshot++)
        {
            const ulong otherCitySubRegion = 100001004001;
            await Sync(context, otherCitySubRegion, 166937, 32196, 32216);
            Assert.Equal(0, await Report(context, eventId));
            Assert.Equal(0, await Report(context, eventId));
            Assert.Equal(snapshot == 2, context.Player.IsGlobalConditionMet(conditionId));
        }
    }

    [Fact]
    public async Task AReportNeedsASyncedPositionInRange()
    {
        var context = Enter(HotelMap);
        Assert.Equal(InvalidEvent, await Report(context, HotelPointEvent));
        await Sync(context, CityMap, -150, 19810, 0);
        Assert.Equal(InvalidEvent, await Report(context, HotelPointEvent));
        await Sync(context, HotelMap, -150, 19810, 351);
        Assert.Equal(InvalidEvent, await Report(context, HotelPointEvent));
        Assert.False(context.Player.IsGlobalConditionMet(HotelPointCondition));

        await Sync(context, HotelMap, -150, 19810, 350);
        Assert.Equal(InvalidEvent, await Report(context, 0));
        Assert.Equal(0, await Report(context, HotelPointEvent));
        Assert.True(context.Player.IsGlobalConditionMet(HotelPointCondition));
    }

    private NetContext Enter(ulong mapId)
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "point-range-test", "point-range-test", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        Assert.Equal(0, player.Map.BeginEnter(mapId, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        return new NetContext(player, null!, null!, null!, fixture.Data, null!);
    }

    private static Task Sync(NetContext context, ulong mapId, int x, int y, int z) =>
        new HandleLocationSync(NullLogger<HandleLocationSync>.Instance).OnPacket(context, new CSLocationSync {
            MapId = mapId, Location = new Vector3Int { X = x, Y = y, Z = z }
        });

    private static async Task<int> Report(NetContext context, uint id) =>
        (await new HandleGlobalEvents().Progress(context, new CSProgressEventTrigger {
            Event = PointRangeType, Args = { ByteString.CopyFromUtf8(id.ToString(CultureInfo.InvariantCulture)) }
        })).Result;
}
