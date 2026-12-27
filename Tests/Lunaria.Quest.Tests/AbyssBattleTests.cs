using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client names an Abyss battle by its layer row, for the entry, the monster data and the leave.</summary>
[Collection("quest-gameplay")]
public sealed class AbyssBattleTests(QuestGameplayFixture fixture)
{
    private const EBattleType Type = EBattleType.EnmBattleTypeAbyss;
    private const uint AbyssId = 1000;
    private const ulong City = 100001004001;

    private uint LayerId => fixture.Data.Abyss.Layer(AbyssId, 1)!.Id;
    private uint RoomId => fixture.Data.Abyss.Room(AbyssId, 1, 1)!.Id;
    private uint Field => fixture.Data.Abyss.Room(AbyssId, 1, 1)!.BattleId;

    private Player InFirstRoom()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Abyss.Enter(AbyssId, 1, 1, 700000122);
        player.Map.Load(fixture.Data.Abyss.Layer(AbyssId, 1)!.MapId, 0, [], [], (0, 0, 0));
        Assert.Equal(EnmDungeonsSystemType.EstAbyss, player.CurrentDungeonData().CurSystem);
        return player;
    }

    private int Enter(Player player, ulong play) =>
        player.EnterBattle(new CSEnterBattle { BattleType = Type, BattleFieldId = Field, BattlePlayId = play });

    [Fact]
    public void FirstRoomIsFoughtAndTheLayerIsPassed()
    {
        var player = InFirstRoom();
        var data = player.BattleData.Get(new CSGetBattleDataReq {
            BattleKey = 5, PlayData = new PBBattlePlayData { Type = (uint)Type, Id = LayerId, AttrIds = { 4 } }
        });
        Assert.Equal(0, data.Result);

        Assert.Equal(0, Enter(player, LayerId));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleUid = uid, BattleType = Type, BattleFieldId = Field, BattleKey = 5 }));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleUid = uid, BattleType = Type, BattleFieldId = Field, BattlePlayId = LayerId, BattleKey = 5,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess,
            AntiCheatData = { data.Data.Select(row => new PBBattleAntiCheatData { Id = checked((int)row.AttrId), Hash = row.Data }) }
        }).Result);

        Assert.Equal(0, player.UpdateAbyssProgress(new CSReqAbyssProgressUpdate {
            AbyssId = AbyssId, Layer = 1, Room = 1, FinishTime = 30_000
        }).Result);
        Assert.Equal(0, player.FinishAbyss(new CSReqAbyssFinish { AbyssId = AbyssId, IsWin = true }).Result);
        Assert.Equal(1u, player.Abyss.Layer(AbyssId, 1).Clears);
        Assert.Null(player.Abyss.Active);
    }

    [Fact]
    public void AnotherLayerCannotBeFought()
    {
        var player = InFirstRoom();

        Assert.NotEqual(0, Enter(player, LayerId + 1));
        Assert.Null(player.CurrentBattle);
    }

    [Fact]
    public void TeamsAreEditableAfterLeavingTheMapWithTheRunActive()
    {
        var player = InFirstRoom();
        var team = player.QueryTemporaryTeam((int)EnmTmpTeamType.Abyss, RoomId)!;
        Assert.NotEqual(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, RoomId, team).Result);

        player.Map.Load(City, 0, [], [], (134158, 31936, 33629));
        player.ReconcileTemporaryTeam();

        Assert.NotNull(player.Abyss.Active);
        Assert.Null(player.ActiveTemporaryTeam);
        Assert.Equal(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, RoomId, team).Result);
    }
}
