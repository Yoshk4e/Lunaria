using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class ExposeBattleKeyTests(QuestGameplayFixture fixture)
{
    private const uint Field = 1040102;
    private const ulong StoryMap = 211001001001;

    private Player EnterExposeBattle(bool start)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Map.Load(StoryMap, 0, [], [], (0, 0, 0));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field, BattlePlayId = Field
        }));
        // The client sends the start before the battle field sets its asset handle.
        if (start)
            Assert.Equal(0, player.StartBattle(new CSStartBattle {
                BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field
            }));
        return player;
    }

    private static CSLeaveBattle LeaveReport(Player player, long key) => new() {
        BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose,
        BattleFieldId = Field, BattlePlayId = Field, BattleKey = key,
        BattleResult = EBattleResultType.EnmBattleResultTypeSuccess,
        BattleEndInfo = new BattleEndInfo { BlockId = StoryMap }
    };

    private static CSLeaveBattle IssuedReport(Player player)
    {
        var data = player.BattleData.Get(new CSGetBattleDataReq {
            BattleKey = 1,
            PlayData = new PBBattlePlayData {
                Type = (uint)EBattleType.EnmBattleTypeExpose, Id = Field, Monsters = { 3600401 }, AttrIds = { 4 }
            }
        });
        Assert.Equal(0, data.Result);
        var report = LeaveReport(player, 1);
        foreach (var row in data.Data)
            report.AntiCheatData.Add(new PBBattleAntiCheatData { Id = checked((int)row.AttrId), Hash = row.Data });
        return report;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LeaveWithIssuedKeySettlesBattle(bool start)
    {
        var player = EnterExposeBattle(start);

        Assert.Equal(0, player.LeaveBattle(IssuedReport(player)).Result);
        Assert.Null(player.CurrentBattle);
    }

    [Fact]
    public void AlteredDataCannotSettle()
    {
        var player = EnterExposeBattle(start: true);
        var report = IssuedReport(player);
        report.AntiCheatData.Clear();

        Assert.NotEqual(0, player.LeaveBattle(report).Result);
        Assert.NotNull(player.CurrentBattle);
    }

    [Fact]
    public void UnissuedKeyCannotSettle()
    {
        var player = EnterExposeBattle(start: true);

        Assert.NotEqual(0, player.LeaveBattle(LeaveReport(player, 7)).Result);
        Assert.NotNull(player.CurrentBattle);
    }
}
