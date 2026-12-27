using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoryTeamTests(QuestGameplayFixture fixture)
{
    private Player AtStep(ulong step)
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(205001001001, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        SetStep(player, step);
        player.GrantStarterState();
        return player;
    }

    private static void SetStep(Player player, ulong step) =>
        player.Tasks.Load([(1u, 10001u, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

    [Theory]
    [InlineData(100010146ul, 12u)]
    [InlineData(100010135ul, 13u)]
    public void PersistentObjectSelectsItsTeam(ulong source, uint expected)
    {
        Assert.Equal(expected, fixture.Data.TmpTeams.Resolve(EnmTmpTeamType.World, source, 1)!.Id);
        Assert.Null(fixture.Data.TmpTeams.Resolve(EnmTmpTeamType.World, source, 2));
    }

    [Fact]
    public void ScenarioCanSwitchTeamsAfterBattleEntry()
    {
        var player = AtStep(1000176);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001, BattlePlayId = 100017601
        }));
        var source = new TeamSrc { Src = 100010135, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        var members = player.CurrentTeamMembers().ToArray();
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
        Assert.All(members, id => Assert.True(player.IsBattleParticipant(id)));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.Equal(members, player.CurrentTeamMembers());
    }

    [Fact]
    public void StartedBattleAllowsOnlyTheExistingTeam()
    {
        var player = AtStep(1000143);
        var source = new TeamSrc { Src = 100010146, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001,
            BattleUid = player.CurrentBattle!.Uid
        }));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.NotEqual(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.NotEqual(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
    }

    [Fact]
    public void PreparationCanClearStoryTeam()
    {
        var player = AtStep(1000143);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001 }));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
        Assert.Null(player.ActiveTemporaryTeam);
        Assert.All(player.CurrentTeamMembers(), member => Assert.True(player.IsBattleParticipant(member)));
    }

    [Fact]
    public void BattleEntryExpiresPreviousStorySegment()
    {
        var player = AtStep(1000143);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        var previous = player.CurrentTeamMembers().ToArray();
        // 1000176 follows 1000177 in the configured graph, despite its lower ID.
        SetStep(player, 1000176);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001 }));
        Assert.Null(player.ActiveTemporaryTeam);
        Assert.All(previous, member => Assert.True(player.IsBattleParticipant(member)));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
    }

    [Fact]
    public void DelayedRequestCannotRestoreExpiredTeam()
    {
        var player = AtStep(1000143);
        var old = new TeamSrc { Src = 100010146, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, old));
        SetStep(player, 1000176);
        Assert.True(player.ReconcileTemporaryTeam());
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        var next = player.ActiveTemporaryTeam;
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, old));
        Assert.Same(next, player.ActiveTemporaryTeam);
    }

    [Fact]
    public void ExpiredTeamGivesItsTrialCharactersBack()
    {
        var player = AtStep(1000143);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        var trials = player.CurrentTeamMembers().ToArray();
        Assert.Equal(trials, player.TemporaryCharacters().Select(trial => trial.InstId));
        player.DrainGameplayChanges();

        SetStep(player, 1000176);
        Assert.True(player.ReconcileTemporaryTeam());

        var changes = player.DrainGameplayChanges().ToList();
        var removal = Assert.Single(changes.OfType<SCTmpCharacterDelNtf>());
        Assert.Equal(trials, removal.List);
        Assert.True(changes.FindIndex(change => change is SCCharacterCurTeamRsp) < changes.IndexOf(removal));
        Assert.Empty(player.TemporaryCharacters());
        Assert.Empty(player.TemporarySelections);
    }

    [Fact]
    public void ClearedTeamKeepsItsTrialsWhileTheSegmentLasts()
    {
        var player = AtStep(1000143);
        var source = new TeamSrc { Src = 100010146, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        var trials = player.CurrentTeamMembers().ToArray();
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
        player.ReleaseExpiredTrials();
        Assert.DoesNotContain(player.DrainGameplayChanges(), change => change is SCTmpCharacterDelNtf);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, source));
        Assert.Equal(trials, player.CurrentTeamMembers());
    }

    [Fact]
    public void SavedTrialsOfAFinishedTaskAreDroppedAtLogin()
    {
        var before = AtStep(1000143);
        Assert.Equal(0, before.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        Assert.Equal(0, before.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));

        var player = AtStep(1000143);
        player.LoadTemporaryTeams(before.TemporarySelections, null);
        Assert.NotEmpty(player.TemporaryCharacters());
        player.Tasks.Load([], [(1u, 10001u)]);
        Assert.True(player.Tasks.IsFinished(1, 10001));
        player.CompleteRoleLogin();

        Assert.Empty(player.TemporaryCharacters());
    }

    [Fact]
    public void ScriptedTransitionMayFollowNetworkStart()
    {
        var player = AtStep(1000143);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001 }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001
        }));
        SetStep(player, 1000176);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
        SetStep(player, 1000189);
        Assert.True(player.ReconcileTemporaryTeam());
        Assert.Null(player.ActiveTemporaryTeam);
        Assert.True(player.CurrentBattle!.Started);
    }

    [Fact]
    public void OverlappingScopesCannotReverseHandoff()
    {
        var player = AtStep(1000177);
        var old = new TeamSrc { Src = 100010146, SrcExt = 1 };
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, old));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, old));
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
    }

    [Fact]
    public void TeamRequestMayLeadSavedCheckpoint()
    {
        var player = AtStep(1000170);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010135, SrcExt = 1 }));
        Assert.Equal(13u, player.ActiveTemporaryTeam!.TeamId);
    }

    [Fact]
    public void ScriptedRemovalMayFollowNetworkStart()
    {
        var player = AtStep(1000143);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.World, new TeamSrc { Src = 100010146, SrcExt = 1 }));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001 }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000001
        }));
        SetStep(player, 1000177);
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.None, new TeamSrc()));
        Assert.Null(player.ActiveTemporaryTeam);
        Assert.True(player.CurrentBattle!.Started);
    }

    private const ulong PeerageMap = 209001001001;

    private Player InPeerageBattle(ulong step)
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(PeerageMap, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        player.Tasks.Load([(1u, 91004u, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.GrantStarterState();
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.Map, new TeamSrc { Src = PeerageMap }));
        Assert.Equal(4u, player.ActiveTemporaryTeam!.TeamId);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000103, BattlePlayId = 9100402602
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleType = EBattleType.EnmBattleTypeBoss, BattleFieldId = 1000103, BattleUid = player.CurrentBattle!.Uid
        }));
        return player;
    }

    [Theory]
    [InlineData(91004025ul)]
    [InlineData(91004026ul)]
    public void QuestStepSwapsTheMapTeamDuringBattle(ulong savedStep)
    {
        var player = InPeerageBattle(savedStep);

        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.Map, new TeamSrc { Src = PeerageMap, SrcExt = 91004026 }));

        Assert.Equal(5u, player.ActiveTemporaryTeam!.TeamId);
        var members = player.CurrentTeamMembers().ToArray();
        Assert.Equal(3, members.Length);
        Assert.All(members, id => Assert.True(player.IsBattleParticipant(id)));

        // The step after the boss gives the single character back, possibly before the battle is settled.
        Assert.Equal(0, player.SetTemporaryTeam(EnmTmpTeamType.Map, new TeamSrc { Src = PeerageMap, SrcExt = 91004028 }));
        Assert.Equal(4u, player.ActiveTemporaryTeam!.TeamId);
    }

    [Fact]
    public void MapTeamSwapDuringBattleWaitsForItsStep()
    {
        var player = InPeerageBattle(91004023);

        Assert.NotEqual(0, player.SetTemporaryTeam(EnmTmpTeamType.Map, new TeamSrc { Src = PeerageMap, SrcExt = 91004026 }));
        Assert.Equal(4u, player.ActiveTemporaryTeam!.TeamId);
    }

    [Fact]
    public void MapTeamHandsOverWithoutTheOwnedPartyInBetween()
    {
        const ulong first = 207001001001, second = 207002001001;
        var player = new Player(1, fixture.Data);
        player.Map.Load(first, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        player.Tasks.Load([(1u, 91003u, 91003009ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.GrantStarterState();
        player.SettleMapArrival(first);
        Assert.Equal((EnmTmpTeamType.Map, first), (player.ActiveTemporaryTeam!.Type, player.ActiveTemporaryTeam.Source));
        player.DrainGameplayChanges();

        player.Map.Load(second, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        player.SettleMapArrival(second);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCCharacterCurTeamRsp>());
        Assert.Equal((int)EnmTmpTeamType.Map, (int)update.CurTeam.TeamType);
        Assert.Equal((EnmTmpTeamType.Map, second), (player.ActiveTemporaryTeam!.Type, player.ActiveTemporaryTeam.Source));
    }
}
