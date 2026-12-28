using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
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

    private Player WithTwoRooms(out uint first, out uint second)
    {
        var layer = fixture.Data.Abyss.Layers(AbyssId).First(row => row.RoomId.Count == 2);
        (first, second) = (layer.RoomId[0], layer.RoomId[1]);
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        return player;
    }

    private static TeamData Team(Player player, uint room) => player.QueryTemporaryTeam((int)EnmTmpTeamType.Abyss, room)!;

    [Fact]
    public void RoomsOfALayerDoNotStartWithTheSameCharacters()
    {
        var player = WithTwoRooms(out var first, out var second);
        var starter = Team(player, first);

        Assert.NotEmpty(starter.MemberData);
        Assert.Empty(Team(player, second).MemberData);

        starter.TeamId = second;
        Assert.Equal(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, second, starter).Result);
        Assert.Empty(Team(player, first).MemberData.Select(member => member.InstId)
            .Intersect(Team(player, second).MemberData.Select(member => member.InstId)));
    }

    [Fact]
    public void NextLayerOpensWithTheTeamsAndGemsOfThePreviousOne()
    {
        var player = WithTwoRooms(out var first, out var second);
        var next = fixture.Data.Abyss.Layers(AbyssId).Where(row => row.RoomId.Count == 2).ElementAt(1).RoomId;
        player.GrantRewards([
            new ItemGrant(fixture.Data.Items.CharacterCardFor(1501)!.Value, 1), new ItemGrant(Gem, 1)
        ], EnmItemReason.EnmItemChangeNormal);
        var starter = Team(player, first);
        var other = player.Characters.InstanceOf(1501)!.InstId;

        // Half a layer is not a choice of teams yet.
        Save(player, first, starter.MemberData[0].InstId, starter.MemberData[0].CharacterId);
        Assert.Empty(Team(player, next[1]).MemberData);

        Save(player, second, other, 1501);
        Assert.Equal([starter.MemberData[0].InstId], Team(player, next[0]).MemberData.Select(member => member.InstId));
        Assert.Equal([other], Team(player, next[1]).MemberData.Select(member => member.InstId));
        Assert.All(next, room => Assert.Contains(Gem, Team(player, room).MemberData.Single().GemSlots.Select(gem => gem.GemItemid)));

        // Moving a character to the other room does not bring it back in its former one.
        Save(player, next[0], other, 1501);
        Assert.Empty(Team(player, next[1]).MemberData);
    }

    private const uint Gem = 21501037;

    private static void Save(Player player, uint room, ulong inst, uint character) =>
        Assert.Equal(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, room, new TeamData {
            TeamId = room, MemberData = { new TeamMemberData {
                MemberSlotId = 1, InstId = inst, CharacterId = character,
                GemSlots = { new GemSlotData { GemSlotId = 1, GemItemid = Gem } }
            } }
        }).Result);

    [Fact]
    public void RoomTeamCanBeSavedEmpty()
    {
        var player = WithTwoRooms(out var first, out _);

        Assert.Equal(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, first,
            new TeamData { TeamId = first, MemberData = { new TeamMemberData { MemberSlotId = 1 } } }).Result);
        Assert.Empty(Team(player, first).MemberData);
        Assert.NotEqual(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Dungeon, 3, new TeamData { TeamId = 3 }).Result);
    }

    [Fact]
    public void EmptyRoomTeamStaysEmptyAfterReload()
    {
        var player = WithTwoRooms(out var first, out _);
        Assert.NotEmpty(Team(player, first).MemberData);
        Assert.Equal(0, player.UpdateTemporaryTeam((int)EnmTmpTeamType.Abyss, first, new TeamData { TeamId = first }).Result);

        var save = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        restored.Characters.Load(player.Characters.All);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(save));

        Assert.Contains(restored.TemporarySelections, selection =>
            selection.Type == EnmTmpTeamType.Abyss && selection.Source == first && selection.Members.Count == 0);
        Assert.Empty(Team(restored, first).MemberData);
    }

    [Fact]
    public void ARoomWithoutALayerHasNoFormation()
    {
        const uint roomWithoutLayer = 400101;
        Assert.NotNull(fixture.Data.Abyss.RoomById(roomWithoutLayer));
        var player = new Player(1, fixture.Data);

        Assert.Null(player.QueryTemporaryTeam((int)EnmTmpTeamType.Abyss, roomWithoutLayer));
    }
}
