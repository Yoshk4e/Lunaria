using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoryBattleKeyTests(QuestGameplayFixture fixture)
{
    private Player EnterStoryBattle()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Tasks.Load([(1u, 10001u, 1000176ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001, BattlePlayId = 100017601
        }));
        return player;
    }

    private static CSLeaveBattle LeaveReport(Player player) => new() {
        BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss,
        BattleFieldId = 1000001, BattlePlayId = 100017601, BattleKey = 1,
        BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoryLeaveBindsVerifiedData(bool receivedStart)
    {
        var player = EnterStoryBattle();
        if (receivedStart)
            Assert.Equal(0, player.StartBattle(new CSStartBattle {
                BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss,
                BattleFieldId = 1000001
            }));
        var data = player.BattleData.Get(new CSGetBattleDataReq {
            BattleKey = 1,
            PlayData = new PBBattlePlayData { Type = (uint)EBattleType.EnmBattleTypeBoss, Id = 100017601, AttrIds = { 42011 } }
        });
        Assert.Equal(0, data.Result);
        var report = LeaveReport(player);
        foreach (var row in data.Data)
            report.AntiCheatData.Add(new PBBattleAntiCheatData { Id = checked((int)row.AttrId), Hash = row.Data });
        Assert.Equal(0, player.LeaveBattle(report).Result);
        Assert.Null(player.CurrentBattle);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
    }

    [Fact]
    public void UnissuedStoryKeyCannotSettle()
    {
        var player = EnterStoryBattle();
        Assert.NotEqual(0, player.LeaveBattle(LeaveReport(player)).Result);
        Assert.NotNull(player.CurrentBattle);
    }
}
