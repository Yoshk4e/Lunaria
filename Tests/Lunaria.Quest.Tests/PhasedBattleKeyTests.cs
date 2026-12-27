using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Action 1102504102 fights field 999 in two phases. The client starts and leaves with the key of the field,
/// which holds no monster, and requests the data of each phase under the next keys.</summary>
[Collection("quest-gameplay")]
public sealed class PhasedBattleKeyTests(QuestGameplayFixture fixture)
{
    private const EBattleType Boss = EBattleType.EnmBattleTypeBoss;
    private const uint Field = 999;
    private const ulong Play = 1102504102;
    private const long FieldKey = 14;

    private Player EnterPhasedBattle()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Tasks.Load([(1u, 11025u, 11025041ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        Issue(player, 15, (long)Play, 72002, 72003);
        Issue(player, 16, (long)Play, 72004, 72005);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = Boss, BattleFieldId = Field, BattlePlayId = Play }));
        return player;
    }

    private static void Issue(Player player, long key, long play, params uint[] attributes) =>
        Assert.Equal(0, player.BattleData.Get(new CSGetBattleDataReq {
            BattleKey = key, PlayData = new PBBattlePlayData { Type = (uint)Boss, Id = play, AttrIds = { attributes } }
        }).Result);

    private static int Start(Player player, long key) => player.StartBattle(new CSStartBattle {
        BattleUid = player.CurrentBattle!.Uid, BattleType = Boss, BattleFieldId = Field, BattleKey = key
    });

    private static CSLeaveBattle LeaveReport(Player player) => new() {
        BattleUid = player.CurrentBattle!.Uid, BattleType = Boss, BattleFieldId = Field, BattlePlayId = Play,
        BattleKey = FieldKey, BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
    };

    [Theory]
    [InlineData(FieldKey)]
    [InlineData(0L)]
    [InlineData(null)]
    public void PhasedBattleSettlesWithTheKeyOfItsField(long? startKey)
    {
        var player = EnterPhasedBattle();
        if (startKey is {} key) Assert.Equal(0, Start(player, key));

        Assert.Equal(0, player.LeaveBattle(LeaveReport(player)).Result);
        Assert.Null(player.CurrentBattle);
    }

    [Fact]
    public void KeyLeftByAnEarlierClientRunDoesNotBlockTheField()
    {
        var player = EnterPhasedBattle();
        Issue(player, FieldKey, 100017601, 42011);

        Assert.Equal(0, Start(player, FieldKey));
        Assert.Equal(0, player.LeaveBattle(LeaveReport(player)).Result);
        Assert.Null(player.CurrentBattle);
    }

    [Fact]
    public void FieldWithoutDataCannotEchoAny()
    {
        var player = EnterPhasedBattle();
        Assert.Equal(0, Start(player, FieldKey));
        var report = LeaveReport(player);
        report.AntiCheatData.Add(new PBBattleAntiCheatData { Id = 72002 });

        Assert.NotEqual(0, player.LeaveBattle(report).Result);
        Assert.NotNull(player.CurrentBattle);
    }

    [Fact]
    public void KeyIsRefusedWhenNoPhaseWasIssued()
    {
        var player = EnterPhasedBattle();
        player.BattleData.Clear(new CSClearBattleDataReq { ClearAll = true }, null);

        Assert.NotEqual(0, Start(player, FieldKey));
    }
}
