using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed class NpcPositionLookupTests
{
    private const ulong MapA = 11, MapB = 22;
    private const ulong Savepoint = 20, OtherNpc = 10, MissingPosition = 30, MissingRotation = 31;
    private const ulong SavepointTemplate = 1;
    private const uint SavepointType = 101;

    private static MapAssets Maps() => new(
        new Dictionary<string, PMapDataTable> {
            ["first"] = new() { Id = MapA, DefaultPos = "1.125,-2.125,3.5" },
            ["second"] = new() { Id = MapB, DefaultPos = "0,0,0" }
        },
        [
            new() { Id = Savepoint, MapId = MapA, Type = SavepointType, TemplateId = SavepointTemplate,
                Position = "1.125,-2.125,3.5", Rotation = "1.125,-1.125,0.005" },
            new() { Id = OtherNpc, MapId = MapB, Position = "7,8,9", Rotation = "10,11,12" },
            new() { Id = MissingPosition, MapId = MapA, Rotation = "0,0,0" },
            new() { Id = MissingRotation, MapId = MapA, Position = "0,0,0" }
        ],
        new Dictionary<string, PSavePointTemplateTable> {
            ["default"] = new() { Id = SavepointTemplate, BDefault = true, LocationOffset = "-1.5,2.5,0.5" }
        },
        new Dictionary<string, PTeleportPointTemplateTable>());

    [Fact]
    public void MapQueriesAreDeduplicatedAndSortedByNpcId()
    {
        Assert.Equal([OtherNpc, Savepoint], Maps().NpcPositions([MapB, MapA, MapB, ulong.MaxValue]).Select(npc => npc.Id));
    }

    [Fact]
    public void IdQueriesAreDeduplicatedAndSorted()
    {
        Assert.Equal([OtherNpc, Savepoint], Maps().NpcPositionsById([Savepoint, OtherNpc, Savepoint, ulong.MaxValue])
            .Select(npc => npc.Id));
    }

    [Fact]
    public void WireCoordinatesScaleBeforeRounding()
    {
        var npc = Assert.Single(Maps().NpcPositionsById([Savepoint]));

        Assert.Equal((113, -213, 350), (npc.Pos.X, npc.Pos.Y, npc.Pos.Z));
        Assert.Equal((113, -113, 1), (npc.Rot.X, npc.Rot.Y, npc.Rot.Z));
    }

    [Fact]
    public void SavepointsKeepNativeOffsetRounding()
    {
        var maps = Maps();

        Assert.Equal((-1, 1, 5), maps.SavepointPos(Savepoint)!.Value);
        Assert.Equal((1, -3, 3), maps.SpawnPos(MapA)!.Value);
        Assert.Null(maps.SavepointPos(OtherNpc));
        Assert.Null(maps.SavepointPos(ulong.MaxValue));
    }

    [Fact]
    public void MissingCoordinatesStayExcluded()
    {
        var maps = Maps();

        Assert.Equal([MissingPosition, MissingRotation], maps.MissingNpcPositions);
        Assert.Empty(maps.NpcPositionsById([MissingPosition, MissingRotation]));
        Assert.Equal(Savepoint, Assert.Single(maps.NpcPositions([MapA])).Id);
    }

    [Fact]
    public void RepliesDoNotShareMutableCoordinates()
    {
        var maps = Maps();
        var first = Assert.Single(maps.NpcPositionsById([Savepoint]));
        first.Pos.X = 999;
        first.Rot.Y = 999;

        var next = Assert.Single(maps.NpcPositions([MapA]));
        Assert.Equal(113, next.Pos.X);
        Assert.Equal(-113, next.Rot.Y);
        Assert.NotSame(first.Pos, next.Pos);
        Assert.NotSame(first.Rot, next.Rot);
    }
}
