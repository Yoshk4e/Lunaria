using Lunaria.GameServer.Handlers.Recv;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed partial class BattleLifecycleTests
{
    private HandleBattleReports Reporter() => new(_reports, NullLogger<HandleBattleReports>.Instance);

    [Fact]
    public async Task ActorIdsAreScopedToTheirLists()
    {
        var player = EnterStoryBattle(EnmGender.Male);
        var actor = player.CurrentTeamMembers().First();
        var report = new CSBattleLogReport {
            BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 1, EndFrame = 1,
            State = new PBBattleState {
                FrameId = 1, Characters = { new PBBattleVerifyCharacterState { InstId = actor } },
                Monsters = { new PBBattleVerifyCharacterState { InstId = actor } }
            }
        };

        Assert.Equal(0, (await Reporter().Receive(Context(player), report)).Ret);
    }

    [Theory]
    [InlineData(false, (int)EnmTextCode.EnmTextInvalidArgs)]
    [InlineData(true, 0)]
    public async Task OnlyCharacterIdsMustBeUnique(bool monsters, int expected)
    {
        var player = EnterStoryBattle(EnmGender.Male);
        var actor = player.CurrentTeamMembers().First();
        var snapshot = new PBBattleState { FrameId = 1 };
        var actors = monsters ? snapshot.Monsters : snapshot.Characters;
        actors.Add(new PBBattleVerifyCharacterState { InstId = actor });
        actors.Add(new PBBattleVerifyCharacterState { InstId = actor });
        var report = new CSBattleLogReport {
            BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 1, EndFrame = 1, State = snapshot
        };

        Assert.Equal(expected, (await Reporter().Receive(Context(player), report)).Ret);
    }

    [Theory]
    [InlineData(0u, 0)]
    [InlineData(4u, (int)EnmTextCode.EnmTextBattleVerifyFrameRangeInvalid)]
    [InlineData(5u, 0)]
    public async Task OnlyStampedSnapshotsMustFitTheFrameRange(uint frame, int expected)
    {
        var player = EnterStoryBattle(EnmGender.Male);
        var report = new CSBattleLogReport {
            BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 5, EndFrame = 9,
            State = new PBBattleState { FrameId = frame }
        };

        Assert.Equal(expected, (await Reporter().Receive(Context(player), report)).Ret);
    }

    [Fact]
    public async Task LateTrialSnapshotHasABoundedDrainWindow()
    {
        var time = new ManualBattleTime();
        var player = EnterStoryBattle(EnmGender.Male, time);
        var report = new CSBattleLogReport {
            BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 1, EndFrame = 1,
            State = new PBBattleState {
                FrameId = 1, Characters = { player.CurrentTeamMembers().Select(id => new PBBattleVerifyCharacterState { InstId = id }) }
            }
        };
        Assert.Equal(0, player.LeaveBattle(LeaveReport(player)).Result);
        Assert.Null(player.CurrentBattle);

        Assert.Equal(0, (await Reporter().Receive(Context(player), report)).Ret);
        var unknown = report.Clone();
        unknown.SegmentId = 2;
        unknown.State.Characters.Add(new PBBattleVerifyCharacterState { InstId = ulong.MaxValue });
        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, (await Reporter().Receive(Context(player), unknown)).Ret);

        time.Advance(TimeSpan.FromSeconds(11));
        report.SegmentId = 2;
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifyNotRunning, (await Reporter().Receive(Context(player), report)).Ret);
        Assert.Null(player.CurrentBattle);
    }

    [Fact]
    public async Task DrainWindowDoesNotRunDuringMapEntry()
    {
        var time = new ManualBattleTime();
        var player = EnterStoryBattle(EnmGender.Male, time);
        var report = new CSBattleLogReport { BattleUid = player.CurrentBattle!.Uid, SegmentId = 1, StartFrame = 1, EndFrame = 1 };
        Assert.Equal(0, player.LeaveBattle(LeaveReport(player)).Result);
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);

        time.Advance(TimeSpan.FromSeconds(17));
        Assert.Equal(0, (await Reporter().Receive(Context(player), report)).Ret);

        await new HandleFinEnterMap(NullLogger<HandleFinEnterMap>.Instance).OnPacket(Context(player), new CSFinEnterMap { RoleId = 1 });
        report.SegmentId = 2;
        Assert.Equal(0, (await Reporter().Receive(Context(player), report)).Ret);

        time.Advance(TimeSpan.FromSeconds(11));
        report.SegmentId = 3;
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifyNotRunning, (await Reporter().Receive(Context(player), report)).Ret);
    }

    private sealed class ManualBattleTime : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
