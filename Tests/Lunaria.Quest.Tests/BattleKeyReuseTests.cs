using Lunaria.Game.Player.Managers;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BattleKeyReuseTests(QuestGameplayFixture fixture)
{
    private BattleDataManager AfterClientRestart()
    {
        var earlier = new BattleDataManager(fixture.Data.BattleData, () => 1, 1);
        Assert.Equal(0, earlier.Get(Query(1040102, 4)).Result);
        var manager = new BattleDataManager(fixture.Data.BattleData, () => 1, 1);
        manager.Load(earlier.Save);
        return manager;
    }

    private static CSGetBattleDataReq Query(long play, uint attribute) => new() {
        BattleKey = 2,
        PlayData = new PBBattlePlayData { Type = (uint)EBattleType.EnmBattleTypeExpose, Id = play, AttrIds = { attribute } }
    };

    [Fact]
    public void KeyFromAnEarlierClientRunIsReplaced()
    {
        var manager = AfterClientRestart();

        var reply = manager.Get(Query(110100505, 42011));

        Assert.Equal(0, reply.Result);
        var issued = Assert.Single(manager.Save.Issued);
        Assert.Equal(110100505, issued.PlayId);
        Assert.Equal([42011u], issued.Attributes);
        Assert.True(manager.EchoMatches(2, reply.Data.Select(row =>
            new PBBattleAntiCheatData { Id = checked((int)row.AttrId), Hash = row.Data })));
    }

    [Fact]
    public void KeyOfTheRunningBattleIsKept()
    {
        var manager = AfterClientRestart();

        Assert.NotEqual(0, manager.Get(Query(110100505, 42011), activeKey: 2).Result);
        Assert.Equal(1040102, Assert.Single(manager.Save.Issued).PlayId);
    }
}
