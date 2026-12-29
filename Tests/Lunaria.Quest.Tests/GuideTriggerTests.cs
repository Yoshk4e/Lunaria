using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class GuideTriggerTests(QuestGameplayFixture fixture)
{
    private const uint AppointmentCondition = 422001101;
    private const uint AppointmentCharacter = 1004;
    private const uint AppointmentId = 100401;
    private const uint AppointmentQuest = 91003;
    private const uint HotelEliteGuide = 407001016;
    private const uint HotelBossGuide = 407001015;
    private const EBattleType HotelBattle = EBattleType.EnmBattleTypeWanted;

    [Fact]
    public void WingDeploymentReportUnlocksFlightGuide()
    {
        const uint conditionId = 51300101;
        const uint eventType = (uint)GlobalEventSub.EnterFlyState;
        const string flightEvent = "513003";
        const string pointRangeEvent = "501001";
        var player = ActivePlayer();
        player.UnlockData();

        Assert.Equal((int)EnmTextCode.EnmTextAchievementInvalidEvent,
            player.TriggerGlobalEvent(eventType, [ByteString.CopyFromUtf8(pointRangeEvent)]).Result);
        Assert.False(player.IsGlobalConditionMet(conditionId));

        var args = new[] { ByteString.CopyFromUtf8(flightEvent) };
        Assert.Equal(0, player.TriggerGlobalEvent(eventType, args).Result);
        Assert.Equal(0, player.TriggerGlobalEvent(eventType, args).Result);

        Assert.True(player.IsGlobalConditionMet(conditionId));
        Assert.Equal(1ul, player.GlobalEvents.Value(GlobalEventSub.EnterFlyState, []));
        Assert.Contains(player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(conditionId));
    }

    [Fact]
    public void CharacterTrialGuideUnlocksOnBattleStart()
    {
        const uint conditionId = 604001101;
        const uint dungeonId = 310001;
        const uint fieldId = 250401501;
        const EBattleType battleType = EBattleType.EnmBattleTypeRepeatDungeon;
        var player = ActivePlayer();
        player.GrantStarterState();
        player.Dungeons.Enter(dungeonId, 0, 1);
        player.UnlockData();

        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = battleType, BattleFieldId = fieldId, BattlePlayId = dungeonId }));
        var rejected = new CSStartBattle { BattleType = battleType, BattleFieldId = fieldId };
        Assert.NotEqual(0, player.StartBattle(rejected));
        Assert.False(player.IsGlobalConditionMet(conditionId));

        var start = new CSStartBattle { BattleUid = player.CurrentBattle!.Uid, BattleType = battleType, BattleFieldId = fieldId };
        Assert.Equal(0, player.StartBattle(start));
        Assert.Equal(0, player.StartBattle(start));

        Assert.True(player.IsGlobalConditionMet(conditionId));
        var counter = Assert.Single(player.GlobalEvents.Save.Counters, counter => counter.SubType == GlobalEventSub.StartBattleField);
        Assert.Equal(1ul, counter.Value);
        Assert.Contains(player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(conditionId));
    }

    [Fact]
    public void AppointmentGuideUnlocksOnQuestCompletion()
    {
        const ulong finalStep = 91003022;
        const ulong destination = 100001001001;
        var player = ActivePlayer();
        AddAppointmentCharacter(player, level: 4);
        player.Tasks.Load([(TaskAssets.QuestMain, AppointmentQuest, finalStep, Array.Empty<(ulong, uint, uint)>())], []);

        Assert.DoesNotContain(AppointmentCondition, player.UnlockData().UnlockConditionList);
        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptFailed, player.AcceptAffinityDate(AppointmentId).Result);
        Assert.Equal(0, player.Map.BeginEnter(destination, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());

        player.SettleMapArrival(destination);

        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, AppointmentQuest));
        Assert.Contains(player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(AppointmentCondition));
        Assert.Equal(0, player.AcceptAffinityDate(AppointmentId).Result);
    }

    [Fact]
    public void AppointmentGuideUnlocksOnAffinityLevelUp()
    {
        const uint levelBeforeUnlock = 3;
        const uint preferredGift = 21900003;
        var player = ActivePlayer();
        var exp = fixture.Data.Affinity.Level(AppointmentCharacter, levelBeforeUnlock)!.Exp - 1;
        var uid = AddAppointmentCharacter(player, levelBeforeUnlock, exp);
        player.Tasks.Load([], [(TaskAssets.QuestMain, AppointmentQuest)]);
        player.Bag.Add(preferredGift, 1);

        Assert.DoesNotContain(AppointmentCondition, player.UnlockData().UnlockConditionList);
        Assert.Equal((int)EnmTextCode.EnmTextTaskAcceptFailed, player.AcceptAffinityDate(AppointmentId).Result);
        Assert.Equal(0, player.GiveAffinityGifts(uid, [new(preferredGift, 1)], isInvite: false).Result);

        Assert.Contains(player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(AppointmentCondition));
        Assert.Contains(AppointmentCondition, player.UnlockData().UnlockConditionList);
    }

    [Theory]
    [InlineData(10102u, 1138u, HotelEliteGuide, HotelBossGuide)]
    [InlineData(10105u, 1142u, HotelBossGuide, HotelEliteGuide)]
    public void HotelGuideUnlocksOnMatchingVictory(uint entry, uint room, uint guide, uint otherGuide)
    {
        var player = ActivePlayer();
        SetHotelRoom(player, entry, room);
        Assert.DoesNotContain(guide, player.UnlockData().UnlockConditionList);

        Assert.False(FinishHotelBattle(player, EBattleResultType.EnmBattleResultTypeDeadFail).WantedStepCompleted);
        Assert.False(player.IsGlobalConditionMet(guide));

        Assert.True(FinishHotelBattle(player, EBattleResultType.EnmBattleResultTypeSuccess).WantedStepCompleted);

        Assert.True(player.IsGlobalConditionMet(guide));
        Assert.False(player.IsGlobalConditionMet(otherGuide));
        Assert.Contains(player.DrainGameplayChanges().OfType<SCUnlockConditionUpdateNtf>(),
            message => message.UnlockConditionList.Contains(guide));
        Assert.Empty(fixture.Data.Unlocks.WantedRoomClearEvents(WantedModeType.BionicPilot, room));
    }

    [Fact]
    public void OtherHotelRoomsLeaveBothGuidesLocked()
    {
        const uint hotelEntry = 10101;
        const uint openingBattleRoom = 11;
        var player = ActivePlayer();
        SetHotelRoom(player, hotelEntry, openingBattleRoom);

        Assert.True(FinishHotelBattle(player, EBattleResultType.EnmBattleResultTypeSuccess).WantedStepCompleted);

        Assert.False(player.IsGlobalConditionMet(HotelEliteGuide));
        Assert.False(player.IsGlobalConditionMet(HotelBossGuide));
    }

    private void SetHotelRoom(Player player, uint entryId, uint room)
    {
        var assets = fixture.Data;
        var entry = assets.Wanted.Entry(entryId)!;
        var poster = assets.Wanted.Poster(entry.WantedPosterId)!;
        player.GrantStarterState();
        player.Wanted.Enter(entry.Id, player.Characters.All.Select(row => row.CharacterId).ToArray());
        var run = player.Wanted.CaptureRun()!;
        var process = Enumerable.Range(1, (int)run.MaxStep).SelectMany(step => assets.Wanted.StepsOf(run.RouteId, (uint)step))
            .Single(row => row.Pool.Any(pool => assets.WantedEventPools.Contains(pool, room)));
        player.Wanted.Load([], run with {
            Step = process.StepCount,
            Current = new WantedStepSnapshot(EnmWantedStepStatus.EnmWssStart, process.Id, room, false, [])
        });
        player.Map.Load(poster.MapId, 0, [], [], (0, 0, 0));
    }

    private Player.BattleLeaveOutcome FinishHotelBattle(Player player, EBattleResultType result)
    {
        var wanted = fixture.Data.Wanted;
        var poster = wanted.Entry(player.Wanted.CurrentEntryId)!.WantedPosterId;
        var field = wanted.Event(player.Wanted.CurrentEventId)!.StepStartAdd.Select(wanted.Npc)
            .Where(npc => npc is not null).Select(npc => npc!.Params).First(player.Wanted.MatchesBattle);
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = HotelBattle, BattleFieldId = field, BattlePlayId = poster }));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleType = HotelBattle, BattleFieldId = field, BattleUid = uid }));
        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleType = HotelBattle, BattleFieldId = field, BattlePlayId = poster, BattleUid = uid, BattleResult = result
        });
        Assert.Equal(0, outcome.Result);
        return outcome;
    }

    private static ulong AddAppointmentCharacter(Player player, uint level, uint exp = 0)
    {
        var uid = player.Characters.Add(player.Guid, AppointmentCharacter).InstId;
        player.Affinities.Load(new AffinitySave { Characters = [new(uid, level, exp)] },
            instance => player.Characters.Get(instance)?.CharacterId);
        return uid;
    }

    private Player ActivePlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Account.Bind(1, "guide-test", "guide-test", player.UtcNow);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }
}
