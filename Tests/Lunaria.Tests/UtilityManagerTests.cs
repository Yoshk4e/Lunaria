using Lunaria.Game.Characters;
using Lunaria.Game.Inventory;
using Lunaria.Game.Player;
using Lunaria.Game.World;
using Lunaria.Tests.Support;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection(AssetsCollection.Name)]
public sealed class UtilityManagerTests(TestAssets fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Collection_ChestDrawsOneCollectionPerGroupAndGrantsItsDrop()
    {
        var own = fixture.Data.DropTable.Roll(700, new FixedRoll(0));

        // Group 1 weights 700:70 and 701:30. Roll 80 picks 701. Roll 10 picks the chest and adds nothing.
        var drawn = fixture.Data.Collections.Rewards(TestAssets.Collection, new FixedRoll(80));
        var self = fixture.Data.Collections.Rewards(TestAssets.Collection, new FixedRoll(10));

        Assert.NotEmpty(own);
        Assert.Equal(own.Concat(own), drawn);
        Assert.Equal(own, self);
    }

    private sealed class FixedRoll(long value) : Random
    {
        public override long NextInt64(long maxValue) => value;
    }

    [Fact]
    public void Cooldown_SharedTypeCannotBeShortenedByASecondStart()
    {
        var manager = new ItemCooldownManager();
        var first = manager.Start(1, 60, Now);
        Assert.Equal(first, manager.Start(1, 10, Now.AddSeconds(1)));
        Assert.Equal(Now.AddSeconds(60), manager.ReadyAt(1));
        Assert.Equal((uint)Now.AddSeconds(70).ToUnixTimeSeconds(), manager.Start(1, 60, Now.AddSeconds(10)));
    }

    [Fact]
    public void Cooldown_PublishedReadySecondMatchesTheServerDeadline()
    {
        var manager = new ItemCooldownManager();
        var started = Now.AddMilliseconds(750);
        var wire = manager.Start(1, 60, started);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(wire), manager.ReadyAt(1));
        Assert.True(manager.ReadyAt(1) >= started.AddSeconds(60));
        Assert.Equal(0u, manager.Start(1, 0, started));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(wire), manager.ReadyAt(1));
    }

    [Fact]
    public void Map_TeleportMustBelongToTheDestinationMap()
    {
        var map = new MapManager(fixture.Data);
        map.Load(TestAssets.StarterMap, TestAssets.DefaultSavepoint, [TestAssets.DefaultSavepoint], [], (1, 2, 3));
        Assert.Equal(0, map.UnlockTeleport(TestAssets.Teleport));
        map.ClearDirty();
        Assert.NotEqual(0, map.BeginEnter(TestAssets.SecondMap, TestAssets.Teleport).Code);
        Assert.Equal(TestAssets.StarterMap, map.MapId);
        Assert.Equal(0ul, map.TeleportId);
        Assert.False(map.IsDirty);
    }

    [Fact]
    public void Map_RespawnClearsThePreviousTeleportDestination()
    {
        var map = new MapManager(fixture.Data);
        map.Load(TestAssets.StarterMap, TestAssets.DefaultSavepoint, [TestAssets.DefaultSavepoint], [], (1, 2, 3));
        map.UnlockTeleport(TestAssets.Teleport);
        Assert.Equal(0, map.BeginEnter(TestAssets.StarterMap, TestAssets.Teleport).Code);
        Assert.Equal(0, map.FinishEnter());
        map.Respawn();
        Assert.Equal(0ul, map.TeleportId);
        Assert.Equal(EnmBornPosType.EnmBornSavePoint, map.BornPosType);
        Assert.Equal(fixture.Data.Maps.SavepointPos(map.Savepoint), map.Position);
    }

    [Fact]
    public void Map_RebornPointUsesOnlyLocalSavepointsWithoutRebinding()
    {
        var map = new MapManager(fixture.Data);
        map.Load(TestAssets.StarterMap, TestAssets.DefaultSavepoint, [TestAssets.DefaultSavepoint], [], (1, 2, 3));
        Assert.Equal((TestAssets.StarterMap, TestAssets.DefaultSavepoint), map.RebornPoint());

        // The second map has no default savepoint.
        Assert.Equal(0, map.BeginEnter(TestAssets.SecondMap, 0).Code);
        Assert.Equal((TestAssets.SecondMap, 0ul), map.RebornPoint());

        // Unlocking a point makes it available for respawn without binding it.
        Assert.Equal(0, map.UnlockSavepoint(11));
        Assert.Equal((TestAssets.SecondMap, 11ul), map.RebornPoint());
        Assert.Equal(0ul, map.Savepoint);
        Assert.Equal(0, map.BeginEnter(TestAssets.StarterMap, 0).Code);
        Assert.Equal((TestAssets.StarterMap, TestAssets.DefaultSavepoint), map.RebornPoint());
    }

    [Fact]
    public void Map_FirstPositionSyncAtArrivalChangesSpawnModeWithoutRewritingCoordinates()
    {
        var map = new MapManager(fixture.Data);
        map.Load(TestAssets.StarterMap, TestAssets.DefaultSavepoint, [TestAssets.DefaultSavepoint], [], (1, 2, 3));
        Assert.Equal(0, map.BeginEnter(TestAssets.StarterMap, 0).Code);
        Assert.False(map.SyncPosition((99, 99, 99)));
        Assert.Equal(0, map.FinishEnter());
        map.ClearDirty();
        Assert.True(map.SyncPosition(map.Position));
        Assert.Equal(EnmBornPosType.EnmBornPosition, map.BornPosType);
        Assert.False(map.IsDirty);
        map.ClearDirty();
        Assert.True(map.SyncPosition(map.Position));
        Assert.False(map.IsDirty);
    }

    [Fact]
    public void Map_UnlockDoesNotRebindAndTrackedPinsRemainDistinctAcrossReload()
    {
        var map = new MapManager(fixture.Data);
        map.Load(TestAssets.StarterMap, TestAssets.DefaultSavepoint, [TestAssets.DefaultSavepoint], [], (1, 2, 3));
        Assert.Equal(0, map.UnlockSavepoint(TestAssets.OtherSavepoint));
        Assert.Equal(TestAssets.DefaultSavepoint, map.Savepoint);
        Assert.Equal(0, map.BindSavepoint(TestAssets.OtherSavepoint));
        Assert.NotEqual(0, map.BindSavepoint(ulong.MaxValue));
        Assert.Equal(0, map.TrackTarget(TestAssets.StarterMap, 123, 1));
        Assert.Equal(0, map.TrackTarget(TestAssets.StarterMap, 123, 1));
        Assert.Equal(0, map.TrackTarget(TestAssets.SecondMap, 123, 1));
        Assert.NotEqual(0, map.TrackTarget(TestAssets.ClientOnlyMap, 123, 1));
        var restored = new MapManager(fixture.Data);
        restored.Load(map.MapId, map.Savepoint, map.UnlockedSavepoints, map.UnlockedTeleports, map.Position,
            map.TrackedTargets.Select(t => (t.MapId, t.TagId, t.TagType)));
        Assert.Equal(map.Savepoint, restored.Savepoint);
        Assert.Equal(2, restored.TrackedTargets.Count);
        Assert.Equal(0, restored.CancelTrackTarget(TestAssets.StarterMap, 123, 1));
        Assert.Equal(TestAssets.SecondMap, Assert.Single(restored.TrackedTargets).MapId);
    }

    [Fact]
    public void SkillGrowth_RejectsInsufficientPaymentAndStopsAtItsPricedCeiling()
    {
        var player = Fresh();
        var group = TestAssets.PricedGroup;
        var initial = player.Skills.GroupLevel(group);
        Assert.NotEqual(0, player.RaiseSkillGroup(group));
        Assert.Equal(initial, player.Skills.GroupLevel(group));
        var max = fixture.Data.Skills.MaxLevel(group);
        for (var level = initial!.Value + 1; level <= max; level++)
        {
            var cost = fixture.Data.Skills.CostOf(group, level)!;
            player.Wallet.Credit(TestAssets.CoinMoneyType, cost.Coin);
            foreach (var item in cost.Items) player.Bag.Add(item.ItemId, item.Count);
            Assert.Equal(0, player.RaiseSkillGroup(group));
            Assert.Equal(0, player.Wallet.Balance(TestAssets.CoinMoneyType));
            Assert.All(cost.Items, item => Assert.Equal(0u, player.Bag.CountOf(item.ItemId)));
        }
        Assert.NotEqual(0, player.RaiseSkillGroup(group));
        Assert.NotEqual(0, player.RaiseSkillGroup(TestAssets.LockedGroup));
        Assert.Equal(max, player.Skills.GroupLevel(group));
    }

    [Fact]
    public void Talents_RequireOwnershipLevelAndParents_AndNotifyOnlySuccessfulUnlocks()
    {
        var player = Fresh();
        var owned = Assert.Single(player.Characters.All);
        Assert.NotEqual(0, player.LevelUpTalent(ulong.MaxValue, 1));
        Assert.NotEqual(0, player.LevelUpTalent(owned.InstId, 1));
        Assert.NotEqual(0, player.LevelUpTalent(owned.InstId, 11));
        Assert.Empty(player.DrainGameplayChanges());
        player.Characters.Load([owned with { Level = 50, BreakLevel = 4 }]);
        Assert.Equal((int)EnmTextCode.EnmTextTalentParentLocked, player.LevelUpTalent(owned.InstId, 11));
        Assert.Empty(player.DrainGameplayChanges());
        player.Wallet.Credit(TestAssets.CoinMoneyType, 4500);
        player.Bag.Add(11401001, 2);
        Assert.Equal(0, player.LevelUpTalent(owned.InstId, 6));
        Assert.NotEmpty(player.DrainGameplayChanges());
        Assert.NotEqual(0, player.LevelUpTalent(owned.InstId, 6));
        Assert.NotEqual(0, player.LevelUpTalent(owned.InstId, 128));
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void Talents_ChargeTheirCostAndApplySkillAndAttributeContent()
    {
        var player = Fresh();
        var owned = Assert.Single(player.Characters.All);
        var attack = fixture.Data.Inside.Attr.Atk;
        int AttackMultiplier() => player.Characters.AttribData(owned.InstId).AttribData.Single(a => a.AttribType == attack).TotalMulti;
        player.Characters.Load([owned with { Level = 30, BreakLevel = 2 }]);
        var before = AttackMultiplier();
        player.Wallet.Credit(TestAssets.CoinMoneyType, 8250);
        player.Bag.Add(11401001, 5);
        Assert.Equal(0, player.LevelUpTalent(owned.InstId, 1));
        Assert.Equal(4500, player.Wallet.Balance(TestAssets.CoinMoneyType));
        Assert.Equal(2u, player.Bag.CountOf(11401001));
        Assert.Equal(1u, player.Skills.TalentsOf(owned.InstId).Node(1).Level);
        Assert.Equal(0, player.LevelUpTalent(owned.InstId, 6));
        Assert.Equal(0, player.Wallet.Balance(TestAssets.CoinMoneyType));
        Assert.Equal(0u, player.Bag.CountOf(11401001));
        Assert.Equal(before + 160, AttackMultiplier());
        Assert.Contains(player.DrainGameplayChanges().OfType<SCOutsideAttribNtf>(),
            n => n.Data.AttribData.Any(a => a.AttribType == attack && a.TotalMulti == before + 160));
    }

    [Fact]
    public void Talents_ReapplyTheirSkillLevelsAfterASaveClampedThem()
    {
        var player = Fresh();
        var owned = Assert.Single(player.Characters.All);
        player.Skills.Load([(TestAssets.PricedGroup, uint.MaxValue), (TestAssets.LockedGroup, 1u)],
            [(owned.InstId, new TalentState().WithNode(new(1, 2, 0)).WithNode(new(6, 1, 0)))], player.Characters);
        Assert.Null(player.Skills.GroupLevel(TestAssets.LockedGroup));
        Assert.Equal(fixture.Data.Skills.MaxLevel(TestAssets.PricedGroup), player.Skills.GroupLevel(TestAssets.PricedGroup));
        player.Skills.ReconcileRoster(player.Characters);
        Assert.Equal(2u, player.Skills.TalentsOf(owned.InstId).Node(1).Level);
        Assert.Equal(1u, player.Skills.TalentsOf(owned.InstId).Node(6).Level);
    }

    [Fact]
    public void Motive_EquippedBonusRaisesFinalAttributesUntilUnequipped()
    {
        var player = Fresh();
        var owned = Assert.Single(player.Characters.All);
        var maxHp = fixture.Data.Inside.Attr.Maxhp;
        var atk = fixture.Data.Inside.Attr.Atk;
        PBAttribDataElem Attr(int id) => player.Characters.AttribData(owned.InstId).AttribData.Single(a => a.AttribType == id);
        var hpBefore = Attr(maxHp);
        var atkBefore = Attr(atk);
        var motive = player.Motives.Add(player.Guid, 12051001, 1).UniqId;

        Assert.Equal(0, player.EquipMotive(motive, owned.InstId));
        // Flat motive bonuses contribute to the base before multipliers.
        Assert.Equal(hpBefore.TotalBase + 228 * 10_000, Attr(maxHp).TotalBase);
        Assert.Equal(hpBefore.FinalValue() + 228 * 10_000, Attr(maxHp).FinalValue());
        // Level one scales the 441 attack by 10%, then applies the 16% sub-attribute.
        var baseAttack = atkBefore.TotalBase + 441 * 1_000;
        Assert.Equal(baseAttack, Attr(atk).TotalBase);
        Assert.Equal(atkBefore.TotalMulti + 1600, Attr(atk).TotalMulti);
        Assert.Equal(baseAttack * 116L / 100, Attr(atk).FinalValue());
        Assert.Single(player.DrainGameplayChanges().OfType<SCOutsideAttribNtf>());
        // Current HP is stored in whole points even when MAXHP has a fractional part.
        var fullHp = Attr(maxHp).FinalValue() / 10_000;
        Assert.Equal(fullHp, player.Characters.Hp(owned.InstId));
        Assert.Equal(fullHp * 10_000, Attr(fixture.Data.Inside.Attr.Hp).FinalValue());
        Assert.Equal(0, player.Characters.SetHp(owned.InstId, int.MaxValue));
        Assert.Equal(fullHp * 10_000, Attr(fixture.Data.Inside.Attr.Hp).FinalValue());

        Assert.Equal(0, player.UnequipMotive(motive, owned.InstId));
        Assert.Equal(hpBefore.FinalValue(), Attr(maxHp).FinalValue());
        Assert.Equal(atkBefore.FinalValue(), Attr(atk).FinalValue());
        Assert.Single(player.DrainGameplayChanges().OfType<SCOutsideAttribNtf>());
    }

    [Fact]
    public void Guides_OnlyUnlockedEntriesCanBeReadAndNotificationIsNotRepeated()
    {
        var player = Fresh();
        Assert.Empty(player.ReadGuides([TestAssets.Guide, TestAssets.UnknownGuide]).Changed);
        Assert.Empty(player.DrainGameplayChanges());
        Assert.False(player.Guides.IsRead(TestAssets.Guide));
        Assert.Equal(TestAssets.Guide, Assert.Single(player.ReadGuides([TestAssets.Guide]).Changed));
        Assert.True(player.Guides.IsRead(TestAssets.Guide));
        player.DrainGameplayChanges();
        Assert.Empty(player.ReadGuides([TestAssets.Guide]).Changed);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void ItemUse_PublishesTemporaryLiquid()
    {
        var player = Fresh();
        player.Bag.Add(TestAssets.LiquidItem, 1);
        player.Bag.DrainChanged();

        var initial = player.Teams.TemporaryLiquidNotification();
        var used = player.UseItem(TestAssets.LiquidItem, count: 1, []);
        Assert.NotEqual(initial, player.Teams.TemporaryLiquidNotification());

        Assert.Equal(0, used.Code);
        Assert.Equal(1u, used.Used);
        var changes = player.DrainGameplayChanges();
        Assert.Equal(player.Teams.TemporaryLiquidNotification(), Assert.Single(changes.OfType<SCTemporaryLiquidPoolNtf>()));
        Assert.Empty(changes.OfType<SCOutsideAttribNtf>());
        Assert.Single(changes.OfType<SCItemBagChangeNtf>());
        Assert.Empty(player.DrainGameplayChanges());
    }

    private Player Fresh()
    {
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        player.Skills.GrantStarter(player.Characters);
        return player;
    }
}
