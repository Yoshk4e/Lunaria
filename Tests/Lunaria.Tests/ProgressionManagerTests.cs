using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class ProgressionManagerTests(BundledGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;
    private static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void DailyMission_UnrelatedEventStillReportsTheDayReset()
    {
        var clock = new ManualClock(Now);
        var manager = new DailyMissionManager(Assets.DailyMissions, clock);
        var mission = Assets.DailyMissions.Missions.First();
        Assert.True(manager.Record(mission.SubType, mission.Args, uint.MaxValue));
        Assert.Contains(manager.ClaimActivePoints().MissionItems, row => row.MissionId == mission.Id);
        clock.Now = Now.AddDays(1);
        Assert.True(manager.Record((GlobalEventSub)int.MaxValue, [], 1));
        Assert.Empty(manager.Missions);
        Assert.Equal(0u, manager.ActivePoint);
        Assert.False(manager.Record((GlobalEventSub)int.MaxValue, [], 1));
    }

    [Fact]
    public void DailyMission_ZeroProgressDoesNotInventMissionState()
    {
        var manager = new DailyMissionManager(Assets.DailyMissions, new ManualClock(Now));
        manager.AdvanceTime(Now);
        manager.ClearDirty();
        var mission = Assets.DailyMissions.Missions.First();
        Assert.False(manager.Record(mission.SubType, mission.Args, 0));
        Assert.Empty(manager.Missions);
        Assert.False(manager.IsDirty);
    }

    [Fact]
    public void DailyMission_PointClaimsAndRewardClaimsResetTogetherAndSurviveReload()
    {
        var clock = new ManualClock(Now);
        var manager = new DailyMissionManager(Assets.DailyMissions, clock);
        var missions = Assets.DailyMissions.Missions;
        var expectedPoints = (uint)missions.Sum(row => (long)row.ActivePoint);
        Assert.Empty(manager.ClaimActivePoints().MissionItems);
        foreach (var mission in missions)
            manager.Record(mission.SubType, mission.Args, uint.MaxValue);
        Assert.Equal(missions.Count, manager.ClaimActivePoints().MissionItems.Count);
        Assert.Empty(manager.ClaimActivePoints().MissionItems);
        Assert.Equal(expectedPoints, manager.ActivePoint);
        Assert.NotEmpty(manager.ClaimRewards());
        Assert.Empty(manager.ClaimRewards());
        var restored = new DailyMissionManager(Assets.DailyMissions, clock);
        restored.Load(manager.DayAnchor.ToUnixTimeSeconds(), manager.Missions.Values, manager.ClaimedRewards);
        Assert.Equal(manager.ToDailyMissionData(), restored.ToDailyMissionData());
        clock.Now = Now.AddDays(-1);
        Assert.False(restored.AdvanceTime(clock.Now));
        Assert.Equal(expectedPoints, restored.ActivePoint);
        clock.Now = Now.AddDays(1);
        Assert.True(restored.AdvanceTime(clock.Now));
        Assert.Empty(restored.Missions);
        Assert.Empty(restored.ClaimedRewards);
        Assert.Equal(0u, restored.ActivePoint);
        Assert.False(restored.AdvanceTime(clock.Now));
    }

    [Fact]
    public void DailyMission_LargeLoadedPointBalanceCannotWrapWhenClaiming()
    {
        var manager = new DailyMissionManager(Assets.DailyMissions, new ManualClock(Now));
        var mission = Assets.DailyMissions.Missions.First();
        manager.Load(Now.ToUnixTimeSeconds(), [new(mission.Id, uint.MaxValue, false)], []);
        Assert.Equal(mission.NeedCount, manager.Missions[mission.Id].Progress);
        Assert.Equal(0, manager.ClaimActivePoints().Result);
        Assert.Equal(mission.ActivePoint, manager.ActivePoint);
    }

    [Fact]
    public void BattlePass_MixedUnknownQueryIsRejectedBeforeSeedingAnyPass()
    {
        var manager = new BattlePassManager(Assets);
        var response = manager.ToBattlePassData([1001, uint.MaxValue]);
        Assert.NotEqual(0, response.Result);
        Assert.Empty(response.Datas);
        Assert.Empty(manager.Passes);
        Assert.False(manager.IsDirty);
    }

    [Fact]
    public void BattlePass_ReadingInitialProgressDoesNotCreateSaveState()
    {
        var manager = new BattlePassManager(Assets);
        var response = manager.ToBattlePassData([1001, 1001]);
        Assert.Equal(0, response.Result);
        Assert.Equal(1001u, Assert.Single(response.Datas).Id);
        Assert.Equal(0u, manager.TotalExperience(1001));
        Assert.Empty(manager.Passes);
        Assert.False(manager.IsDirty);
    }

    [Fact]
    public void BattlePass_ZeroExperienceDoesNotCreateStateOrReportAChange()
    {
        var manager = new BattlePassManager(Assets);
        Assert.False(manager.AddExp(1001, 0).Changed);
        Assert.Empty(manager.Passes);
        Assert.False(manager.IsDirty);
    }

    [Fact]
    public void BattlePass_UnknownAndUnearnedClaimsCannotPoisonTheRewardPrefix()
    {
        var manager = new BattlePassManager(Assets);
        Assert.Empty(manager.ClaimableLevels(uint.MaxValue));
        manager.MarkAwardClaimed(uint.MaxValue, 1);
        Assert.Empty(manager.Passes);
        manager.AddExp(1001, 150);
        var before = manager.Passes[1001];
        manager.MarkAwardClaimed(1001, uint.MaxValue);
        Assert.Equal(before, manager.Passes[1001]);
        Assert.NotEmpty(manager.ClaimableLevels(1001));
    }

    [Fact]
    public void BattlePass_ClaimedRewardsRemainClaimedAfterReloadAndLaterExperience()
    {
        var player = new Player(1, Assets);
        player.BattlePasses.AddExp(1001, 150);
        var first = player.ClaimBattlePassAwards(1001);
        Assert.Equal(0, first.Code);
        var state = player.BattlePasses.Passes[1001];
        var restored = new Player(2, Assets);
        restored.BattlePasses.Load([(1001, state.Level, state.Exp, state.AwardLevel)]);
        Assert.NotEqual(0, restored.ClaimBattlePassAwards(1001).Code);
        restored.BattlePasses.AddExp(1001, 100);
        Assert.All(restored.BattlePasses.ClaimableLevels(1001), level => Assert.True(level > first.Level));
    }

    [Fact]
    public void SignIn_WindowAndBackwardClockCannotCreateExtraAttendance()
    {
        var manager = new SignInManager(Assets.SignIn);
        var window = new ActivityWindow(Now, Now.AddDays(2));
        void Attend(DateTimeOffset time) => manager.Attend(id => id == 1001 && window.Contains(time), time);
        Attend(Now.AddSeconds(-1));
        Assert.Empty(manager.Save.Calendars);
        Attend(Now);
        Assert.Equal(1u, Assert.Single(manager.Save.Calendars).SignedDays);
        Assert.Equal(0, manager.Claim(1001).Response.Result);
        Attend(Now.AddDays(-1));
        Attend(Now.AddDays(2));
        Assert.Equal(1u, Assert.Single(manager.Save.Calendars).SignedDays);
        Assert.False(manager.HasClaimableDay(1001));
        Assert.NotEqual(0, manager.Claim(uint.MaxValue).Response.Result);
        Assert.NotEqual(0, manager.Claim(1001).Response.Result);
    }

    [Fact]
    public void RegionProgress_LoadClearsPendingUnlocksFromThePreviousState()
    {
        var manager = new RegionProgressManager(Assets);
        var region = Assets.RegionProgress.TrackedSubRegions.First(id => Assets.RegionProgress.Sequences(id).Count > 0);
        Assert.True(manager.SetSequence(region, Assets.RegionProgress.Sequences(region)[0], 1));
        manager.Load([]);
        Assert.Empty(manager.DrainUnlocked());
        Assert.Empty(manager.Subregions);
    }

    [Fact]
    public void RegionProgress_AllConfiguredRewardsRequireProgressAndPayOnceAcrossReload()
    {
        var player = new Player(1, Assets);
        var region = Assets.RegionProgress.TrackedSubRegions.First(id => Assets.RegionProgress.Rewards(id).Count > 0
            && Assets.RegionProgress.Sequences(id).All(s => Assets.RegionProgress.SequenceRow(id, s)?.ParamNum > 0));
        Assert.NotEqual(0, player.ClaimRegionRewards(region).Code);
        foreach (var sequence in Assets.RegionProgress.Sequences(region)) player.RegionProgress.SetSequence(region, sequence, uint.MaxValue);
        Assert.Equal(100u, player.RegionProgress.CompletionPercent(region));
        Assert.Single(player.RegionProgress.DrainUnlocked());
        Assert.Empty(player.RegionProgress.DrainUnlocked());
        Assert.Equal(0, player.ClaimRegionRewards(region).Code);
        var saved = player.RegionProgress.Subregions[region];
        var restored = new Player(2, Assets);
        restored.RegionProgress.Load([(region, saved.Sequences.Select(s => (s.Key, s.Value)), saved.ClaimedValues)]);
        Assert.NotEqual(0, restored.ClaimRegionRewards(region).Code);
        Assert.False(restored.RegionProgress.SetSequence(region, Assets.RegionProgress.Sequences(region)[0], 0));
        Assert.Equal(100u, restored.RegionProgress.CompletionPercent(region));
    }

    [Fact]
    public void Case_PlacingAnAlreadyPlacedClueIsANoop()
    {
        var manager = new CaseManager(Assets);
        Assert.True(manager.OpenCase(1002, Now));
        Assert.True(manager.GiveClue(1002201, Now));
        Assert.Equal(0, manager.PutClues([new() { ClueId = 1002201 }], Now).Result);
        var before = manager.ToCaseData();
        manager.ClearDirty();
        Assert.Equal(0, manager.PutClues([new() { ClueId = 1002201 }], Now).Result);
        Assert.Equal(before, manager.ToCaseData());
        Assert.False(manager.IsDirty);
    }

    [Fact]
    public void Case_LoadWithEveryStageCompleteCannotReopenACompletedInvestigation()
    {
        var manager = new CaseManager(Assets);
        var final = Assets.Cases.Stages.First(stage => stage.CaseId == 1002 && stage.NextStageList.Count == 0);
        manager.Load([new() { CaseId = 1002, Path = [(uint)final.Id] }]);
        Assert.Contains(1002u, manager.Finished);
        Assert.False(manager.OpenCase(1002, Now));
        Assert.Equal(final.Id, manager.States[1002].FinishedPhase);
    }
}
