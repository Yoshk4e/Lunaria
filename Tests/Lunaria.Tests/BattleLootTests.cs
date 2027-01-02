using System.Text.Json;
using Lunaria.Game.Battle;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class BattleLootTests(BundledGameplayFixture fixture)
{
    // Group 39 gives fixed patrol loot. Group 37 has a distinct pack per world level.
    private const uint HarpyField = 109101201;
    private const uint HarpyCluster = 11210501;
    private static readonly DateTimeOffset Start = new(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private (Player Player, ManualClock Clock) Fresh()
    {
        var clock = new ManualClock(Start);
        var player = new Player(1, fixture.Data, clock);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        return (player, clock);
    }

    private static Player.BattleLeaveOutcome Fight(
        Player player, EBattleResultType result, EnmMonsterFromType from = EnmMonsterFromType.EmonsterFromTable,
        EBattleType type = EBattleType.EnmBattleTypePatrol, uint field = HarpyField, uint cluster = HarpyCluster)
    {
        // The leave report identifies the patrol cluster.
        Assert.Equal(0, player.EnterBattle(new() { BattleType = type, BattleFieldId = field, BattlePlayId = field }));
        Assert.Equal(0, player.StartBattle(new() { BattleUid = player.CurrentBattle!.Uid, BattleType = type, BattleFieldId = field }));
        return player.LeaveBattle(new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattlePlayId = field, BattleType = type, BattleFieldId = field, BattleResult = result,
            BattleInstId = cluster, MonsterFromType = from
        });
    }

    [Theory]
    [InlineData(1u, 320401u)]
    [InlineData(2u, 320402u)]
    [InlineData(3u, 320403u)]
    [InlineData(9u, 320407u)]
    public void RewardTier_IsTheHighestLowerLimitNotAboveTheWorldLevel(uint worldLevel, uint drop) =>
        Assert.Equal(drop, fixture.Data.BattleRewards.DropFor(109100101, worldLevel));

    [Fact]
    public void RewardTier_UnknownBattlefieldHasNoLoot()
    {
        Assert.Equal(0u, fixture.Data.BattleRewards.DropFor(1000103, 1));
        Assert.Equal(0u, fixture.Data.BattleRewards.DropFor(HarpyField, 0));
    }

    [Fact]
    public void PatrolVictory_GrantsTheWorldLevelPackAndShowsItAsBattleLoot()
    {
        var (player, _) = Fresh();
        Assert.Equal(1u, player.Progress.WorldLevel);
        var gold = player.OwnedItemCount(1);
        Assert.Equal(320601u, fixture.Data.BattleRewards.DropFor(HarpyField, 1));

        var outcome = Fight(player, EBattleResultType.EnmBattleResultTypeSuccess);

        Assert.Equal(0, outcome.Result);
        Assert.Equal(EnmItemReason.EnmItemChangeBattleEnd, outcome.BattleReward.Reason);
        Assert.Equal(gold + 10000, player.OwnedItemCount(1));
        var show = Assert.Single(outcome.BattleReward.Presentation.OfType<SCAwardShowNtf>());
        Assert.Equal(EnmItemReason.EnmItemChangeBattleEnd, show.Source);
        Assert.Equal([(1u, 10000u)],
            show.Items.Select(item => (item.ItemId, (uint)item.ItemCount)).OrderBy(pair => pair.ItemId));
    }

    [Fact]
    public void PatrolVictory_CoolsTheClusterDownAcrossASaveAndBringsItBackAfterTheDelay()
    {
        var (player, clock) = Fresh();

        const uint dailyCluster = 1120119;
        var outcome = Fight(player, EBattleResultType.EnmBattleResultTypeSuccess, field: 2060501001, cluster: dailyCluster);

        var down = Assert.Single(outcome.Notifications.OfType<SCPatrolMonsterNtf>());
        Assert.Equal((dailyCluster, false), (down.MonsterId, down.CdIsOk));
        Assert.Equal([(long)dailyCluster], player.PatrolCooldowns);
        Assert.True(player.SaveDirty);

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(2, fixture.Data, clock);
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
        Assert.Equal([(long)dailyCluster], restored.PatrolCooldowns);

        clock.Now = fixture.Data.Patrols.CooldownUntil(dailyCluster, Start) - TimeSpan.FromSeconds(1);
        Assert.Empty(restored.AdvanceTime(clock.Now).OfType<SCPatrolMonsterNtf>());
        Assert.Equal([(long)dailyCluster], restored.PatrolCooldowns);

        clock.Now = fixture.Data.Patrols.CooldownUntil(dailyCluster, Start);
        var up = Assert.Single(restored.AdvanceTime(clock.Now).OfType<SCPatrolMonsterNtf>());
        Assert.Equal((dailyCluster, true), (up.MonsterId, up.CdIsOk));
        Assert.Empty(restored.PatrolCooldowns);
        Assert.Empty(restored.AdvanceTime(clock.Now + TimeSpan.FromMinutes(1)).OfType<SCPatrolMonsterNtf>());
    }

    [Fact]
    public void PatrolDefeat_GivesNoLootAndNoCooldown()
    {
        var (player, _) = Fresh();
        var gold = player.OwnedItemCount(1);

        var outcome = Fight(player, EBattleResultType.EnmBattleResultTypeDeadFail);

        Assert.False(outcome.BattleReward.HasChanges);
        Assert.Empty(outcome.Notifications);
        Assert.Empty(player.PatrolCooldowns);
        Assert.Equal(gold, player.OwnedItemCount(1));
    }

    [Fact]
    public void QuestGroupVictory_GivesLootWithoutCooldown()
    {
        var (player, _) = Fresh();

        var outcome = Fight(player, EBattleResultType.EnmBattleResultTypeSuccess, EnmMonsterFromType.EmonsterFromTask);

        Assert.True(outcome.BattleReward.HasChanges);
        Assert.Empty(outcome.Notifications);
        Assert.Empty(player.PatrolCooldowns);
    }

    [Fact]
    public void ResetMonster_ClearsTheCooldownBeforeItEnds()
    {
        var (player, _) = Fresh();
        Fight(player, EBattleResultType.EnmBattleResultTypeSuccess);

        Assert.True(player.Battles.ResetMonster(HarpyCluster));

        Assert.Empty(player.PatrolCooldowns);
        Assert.False(player.Battles.ResetMonster(HarpyCluster));
    }
}
