using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using System.Text.Json;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
[Trait("Category", "AuditRound2")]
public sealed class AuditRound2ProgressionTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void SixtyDailySignIns_KeepCountingAfterTheRewardCalendarEnds()
    {
        var player = new Player(1, fixture.Data);
        var start = player.UtcNow;
        for (var day = 0; day < 60; day++)
            player.SignIn.Attend(id => id == 1001, start.AddDays(day));
        Assert.Equal(60u, player.SignIn.AttendanceDays);
        Assert.Equal(14u, Assert.Single(player.SignIn.Save.Calendars).SignedDays);
        Assert.Equal(14u, player.SignIn.Claim(1001).Response.Day);
        Assert.True(player.SignIn.IsComplete(1001));
    }

    [Fact]
    public void RepeatedLoginAndSignInOnSameDay_CountAttendanceOnce()
    {
        var assets = fixture.Data;
        var player = new Player(1, assets);
        for (var attempt = 0; attempt < 10; attempt++)
        {
            player.SignIn.Attend(id => id == 1001, player.UtcNow);
            player.CompleteRoleLogin();
        }
        Assert.Equal(1u, player.SignIn.AttendanceDays);
        Assert.Single(player.SignIn.Data(1001).SigninDatas, row => row.IsSignedIn);
        Assert.Equal(0, player.SignIn.Claim(1001).Response.Result);
        Assert.NotEqual(0, player.SignIn.Claim(1001).Response.Result);
    }

    [Fact]
    public void FourMatchingCreatures_CompleteDayfairFourCreatureObjectiveAndFinalReward()
    {
        var assets = fixture.LegacyScenarios;
        var player = new Player(1, assets);
        const ulong subRegionId = 100001004002;
        const uint sequenceId = 1142079601;
        var sequence = assets.RegionProgress.SequenceRow(subRegionId, sequenceId)!;
        Assert.Equal(6u, sequence.Type);
        Assert.Equal(4u, sequence.ParamNum);
        Assert.Equal(new ulong[] { 81001, 81002, 81003 }, sequence.ParamId);

        // Set up the preceding exploration: every other objective is already complete.
        foreach (var other in assets.RegionProgress.Sequences(subRegionId).Where(id => id != sequenceId))
            player.RegionProgress.SetSequence(subRegionId, other,
                assets.RegionProgress.SequenceRow(subRegionId, other)!.ParamNum);
        Assert.Equal(0, player.ClaimRegionRewards(subRegionId).Code);
        Assert.Contains(100u, assets.RegionProgress.Rewards(subRegionId).Select(reward => reward.PrograssValue));

        // These bundled item IDs collect four creatures across all three permitted growth IDs.
        player.GrantRewards([new ItemGrant(29900001, 2), new ItemGrant(29900006, 1), new ItemGrant(29900011, 1)],
            EnmItemReason.EnmItemChangeNormal);
        Assert.Equal(4, player.SilverCreatures.Creatures.Count);
        Assert.Equal(4, sequence.ParamId.Sum(id => player.SilverCreatures.CountOfGrowth((uint)id)));
        player.RecalculateRegionProgress();

        Assert.Equal(100u, player.RegionProgress.CompletionPercent(subRegionId));
        var claim = player.ClaimRegionRewards(subRegionId);
        Assert.Equal(0, claim.Code);
        Assert.Equal(new uint[] { 100 }, claim.Values);
    }

    [Fact]
    public void AttendanceAfterRewardCalendarEnds_SurvivesSaveWithoutCountingTheSameDayTwice()
    {
        var player = new Player(1, fixture.Data);
        var start = player.UtcNow;
        for (var day = 0; day < 8; day++) player.SignIn.Attend(id => id == 1019, start.AddDays(day));
        player.CompleteRoleLogin();
        Assert.Equal(8u, player.SignIn.AttendanceDays);
        var saved = JsonSerializer.Deserialize<RoleSaveDocument>(JsonSerializer.Serialize(RoleSaveMapper.Capture(player)))!;
        var restored = new Player(2, fixture.Data);
        RoleSaveMapper.Apply(restored, saved);
        restored.SignIn.Attend(id => id == 1019, start.AddDays(7));
        restored.SignIn.Attend(id => id == 1019, start.AddDays(6));
        Assert.Equal(8u, restored.SignIn.AttendanceDays);
        restored.SignIn.Attend(id => id == 1019, start.AddDays(10));
        restored.CompleteRoleLogin();
        Assert.Equal(9u, restored.SignIn.AttendanceDays);
        Assert.Equal(7u, Assert.Single(restored.SignIn.Save.Calendars).SignedDays);
        Assert.Equal(7u, restored.SignIn.Claim(1019).Response.Day);
    }

    [Fact]
    public void ExtraCreatures_StopAtTheSilvercraftObjective_AndLoadedCountsAreCapped()
    {
        var assets = fixture.LegacyScenarios;
        var player = new Player(1, assets);
        const ulong subRegionId = 100001004002;
        const uint sequenceId = 1142079601;
        var paramNum = assets.RegionProgress.SequenceRow(subRegionId, sequenceId)!.ParamNum;

        player.GrantRewards([new ItemGrant(29900001, 3), new ItemGrant(29900006, 2), new ItemGrant(29900011, 2)],
            EnmItemReason.EnmItemChangeNormal);
        player.RecalculateRegionProgress();
        Assert.Equal(paramNum, player.RegionProgress.Subregions[subRegionId].Sequences[sequenceId]);

        var restored = new Player(2, assets);
        restored.RegionProgress.Load([(subRegionId, [(sequenceId, 16u)], [])]);
        Assert.Equal(paramNum, restored.RegionProgress.Subregions[subRegionId].Sequences[sequenceId]);
    }

    [Fact]
    public void UnlockedCognitoPin_CountsOnlyInItsOwnSubRegion()
    {
        var assets = fixture.Data;
        var player = new Player(1, assets);
        Assert.Equal(100001004002ul, assets.Maps.Teleport(11422401)!.MapId);
        Assert.Equal(0, player.UnlockTeleport(11422401));
        Assert.Equal(1u, player.RegionProgress.Subregions[100001004002].Sequences[1142012401]);
        Assert.False(player.RegionProgress.Subregions.TryGetValue(100001001002, out var other)
            && other.Sequences.GetValueOrDefault(1112012401u) > 0);
    }

    [Fact]
    public void UnrelatedCreature_DoesNotAdvanceDayfairFourCreatureObjective()
    {
        var player = new Player(1, fixture.Data);
        player.GrantRewards([new ItemGrant(29900016, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.Single(player.SilverCreatures.Creatures);
        player.RecalculateRegionProgress();
        Assert.False(player.RegionProgress.Subregions.TryGetValue(100001004002, out var region)
            && region.Sequences.GetValueOrDefault(1142079601u) > 0);
    }
}
