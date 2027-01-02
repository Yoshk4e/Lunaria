using Lunaria.Game.Characters;
using Lunaria.Game.Gacha;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Lunaria.Tests.Support;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection(AssetsCollection.Name)]
public sealed class GachaCatalogTests(TestAssets fixture)
{
    private GameData Assets => fixture.Data;
    private static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);
    private sealed class LowestRoll : Random
    {
        public override double NextDouble() => 0;
        public override int Next(int maxValue) => 0;
    }

    [Fact]
    public void Gacha_NewCharactersHaveTheirSkillGroupsImmediately()
    {
        var player = UnlockedPlayer();
        var banner = Assets.Gacha.Banners.First(b => b.Family == GachaFamily.StandardCharacter);
        player.Bag.Add(Assert.Single(banner.Rules.CurrencyIds), banner.Rules.SingleCost);
        var result = player.DoGacha(banner.Id, false, Now, new LowestRoll());
        Assert.Equal(0, result.Code);
        var character = Assert.Single(player.Characters.All);
        var expected = Assets.Characters.StartingSkillGroups(character.CharacterId).ToArray();
        Assert.NotEmpty(expected);
        foreach (var (group, level) in expected) Assert.Equal(level, player.Skills.GroupLevel(group));
        Assert.Contains(player.Skills.Talents(), t => t.InstId == character.InstId);
        Assert.Single(player.DrainGameplayChanges().OfType<SCCharacterNewcomerNtf>());
    }

    [Fact]
    public void RewardedCharacterAndMotives_AreShownAsPreciousAwards()
    {
        var player = UnlockedPlayer();
        const uint card = 11041001, motive = 12031001;

        var delivery = player.GrantRewards([new ItemGrant(card, 1), new ItemGrant(motive, 2)], EnmItemReason.EnmItemChangeNormal);

        var shown = Assert.Single(delivery.Presentation.OfType<SCPreciousAwardShowNtf>());
        Assert.Equal(EnmItemReason.EnmItemChangeNormal, shown.Source);
        Assert.Equal([card, motive, motive], shown.Items.Select(i => i.ItemId));
        Assert.Equal([true, true, false], shown.Items.Select(i => i.IsNew));

        var popup = Assert.Single(delivery.Presentation.OfType<SCAwardShowNtf>());
        Assert.Equal([(card, 1u), (motive, 2u)], popup.Items.Select(i => (i.ItemId, i.ItemCount)));
    }

    [Fact]
    public void Gacha_ResultScreenListsEachPullByItem()
    {
        var player = UnlockedPlayer();
        var banner = Assets.Gacha.Banners.First(b => b.Family == GachaFamily.StandardCharacter);
        player.Bag.Add(Assert.Single(banner.Rules.CurrencyIds), 2 * banner.Rules.SingleCost);
        var card = banner.FiveStarItems.First();

        var first = Assert.Single(player.DoGacha(banner.Id, false, Now, new LowestRoll()).Delivery!.Rewards.Presentation
            .OfType<SCPreciousAwardShowNtf>());
        Assert.Equal(EnmItemReason.EnmItemChangeGachaReward, first.Source);
        var drawn = Assert.Single(first.Items);
        Assert.Equal(card, drawn.ItemId);
        Assert.True(drawn.IsNew);
        Assert.Empty(drawn.RepeatConvert);

        var again = Assert.Single(Assert.Single(player.DoGacha(banner.Id, false, Now, new LowestRoll()).Delivery!.Rewards
            .Presentation.OfType<SCPreciousAwardShowNtf>()).Items);
        Assert.Equal(card, again.ItemId);
        Assert.False(again.IsNew);
        var bonus = Assets.Gacha.Bonuses;
        var trait = Assets.Constellations.CostItem(Assert.Single(player.Characters.All).CharacterId);
        Assert.Equal([(bonus.MindShardItem, bonus.FiveStar), (trait, 1u)],
            again.RepeatConvert.Select(reward => (reward.ItemId, reward.Count)));
    }

    [Fact]
    public void Gacha_InsufficientFundsAndDailyLimitDoNotChargeOrRoll()
    {
        var player = UnlockedPlayer();
        var banner = Assets.Gacha.Banners.First(row => row.Family == GachaFamily.StandardCharacter);
        var cap = banner.Rules.DailyDrawLimit;
        var currency = Assert.Single(banner.Rules.CurrencyIds);
        var price = banner.Rules.SingleCost;
        Assert.True(cap > 0);
        Assert.NotEqual(0, player.DoGacha(banner.Id, false, Now, new LowestRoll()).Code);
        Assert.Empty(player.Gacha.Save.Pools);
        player.Bag.Add(currency, 20 * price);
        player.Gacha.Load(player.Gacha.Save with {
            Pools = [new(banner.Id, cap - 1, 0, false, cap - 1, Now.ToUnixTimeSeconds())]
        });
        var before = player.Gacha.State(banner.Id);
        Assert.NotEqual(0, player.DoGacha(banner.Id, true, Now, new LowestRoll()).Code);
        Assert.Equal(before, player.Gacha.State(banner.Id));
        Assert.Equal(20 * price, player.Bag.CountOf(currency));
        Assert.Equal(0, player.DoGacha(banner.Id, false, Now, new LowestRoll()).Code);
        var balance = player.Bag.CountOf(currency);
        Assert.NotEqual(0, player.DoGacha(banner.Id, false, Now, new LowestRoll()).Code);
        Assert.Equal(balance, player.Bag.CountOf(currency));
        Assert.Equal(0, player.DoGacha(banner.Id, false, Now.AddDays(1), new LowestRoll()).Code);
        Assert.Equal(1u, player.Gacha.State(banner.Id).DailyCount);
        // The limit is fixed. The mutable counter belongs to the pool state.
        Assert.Equal(cap, player.Gacha.PoolInfo(banner.Id, Now.AddDays(1)).DailyDrawLimit);
        Assert.Equal(cap, new Player(2, Assets).Gacha.PoolInfo(banner.Id, Now).DailyDrawLimit);
    }

    [Fact]
    public void Gacha_ClaimedRebateThresholdSurvivesReload()
    {
        var manager = new GachaManager(Assets.Gacha);
        var banner = Assets.Gacha.Banners.First(row => Assets.Gacha.Rebates(row.Id).Count > 0);
        var milestones = Assets.Gacha.Rebates(banner.Id);
        var first = milestones.Min(m => m.DrawCount);
        manager.Load(manager.Save with { Pools = [manager.State(banner.Id) with { Total = first }] });
        var claim = manager.ClaimRebates(banner.Id, first);
        Assert.Equal(0, claim.Result);
        Assert.Equal(milestones.Where(m => m.DrawCount == first).SelectMany(m => m.Items), claim.Items);
        Assert.Empty(manager.ClaimRebates(banner.Id, first).Items);
        var restored = new GachaManager(Assets.Gacha);
        restored.Load(manager.Save);
        Assert.Empty(restored.ClaimRebates(banner.Id, first).Items);
        Assert.Equal(first, restored.State(banner.Id).ClaimedRebateThrough);
    }

    private Player UnlockedPlayer()
    {
        var player = new Player(1, Assets);
        player.Tasks.Load([], [(TaskAssets.QuestMain, 11002u)]);
        return player;
    }
}

[Collection("bundled-gameplay")]
public sealed class CatalogManagerTests(BundledGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;
    private static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Skills_LoadCannotGrantGroupsForCharactersOutsideTheRoster()
    {
        var player = new Player(1, Assets);
        var groups = Assets.Characters.StartingSkillGroups(1001).ToArray();
        Assert.NotEmpty(groups);
        player.Skills.Load(groups, [], player.Characters);
        Assert.Empty(player.Skills.SkillGroups());
        Assert.NotEqual(0, player.RaiseSkillGroup(groups[0].Group));
    }

    [Fact]
    public void Expose_EverySubregionUsesItsConfiguredNpcGroupsAndWeights()
    {
        var manager = new ExposeManager(Assets.Expose);
        var battles = fixture.Rows("P_NPCGroupEnterBattle").ToDictionary(r => r.GetProperty("npcGroupId").GetUInt64());
        foreach (var row in fixture.Rows("P_SubRegionNPCGroup"))
        {
            var region = row.GetProperty("id").GetUInt64();
            var groups = row.GetProperty("npcGroupIdList").EnumerateArray().Select(v => v.GetUInt64()).ToArray();
            var response = manager.MonsterList(region);
            Assert.Equal(region, response.Subregion);
            Assert.Equal(groups.Where(battles.ContainsKey), response.NpcgroupData.Select(g => g.NpcGroupId));
            Assert.Equal(groups.Where(id => !battles.ContainsKey(id)),
                Assets.Expose.MissingGroups.Where(g => g.SubregionId == region).Select(g => g.NpcGroupId));
            foreach (var group in response.NpcgroupData)
            {
                var expected = battles[group.NpcGroupId].GetProperty("enterBattleList").EnumerateArray()
                    .Select(v => v.GetString()!.Split(',')).Select(v => (ulong.Parse(v[0]), uint.Parse(v[1])));
                Assert.Equal(expected, group.BattleList.Select(b => (b.BattleId, b.Weight)));
            }
        }
        Assert.Empty(manager.MonsterList(ulong.MaxValue).NpcgroupData);
    }

    [Fact]
    public void Case_EvidenceNeedsOwnershipAndCannotLeakFromAnotherCase()
    {
        var manager = new CaseManager(Assets);
        var row = fixture.Rows("P_CaseEvidenceTable").First(r => Assets.Cases.CaseExists(r.GetProperty("caseId").GetUInt32()));
        var caseId = row.GetProperty("caseId").GetUInt32();
        var evidence = row.GetProperty("id").GetUInt64();
        Assert.NotEqual(0, manager.DecryptEvidence(evidence));
        // Opening the case grants its evidence.
        manager.OpenCase(caseId, Now);
        Assert.True(manager.GiveEvidence(evidence));
        Assert.Equal(0, manager.DecryptEvidence(evidence));
        manager.ClearDirty();
        Assert.Equal(0, manager.DecryptEvidence(evidence));
        Assert.False(manager.IsDirty);
        var restored = new CaseManager(Assets);
        restored.Load(manager.States.Values);
        var status = Assert.Single(Assert.Single(restored.ToCaseData().ProcessingCase).EvidenceStatus, item => item.EvidenceId == evidence);
        Assert.Equal(evidence, status.EvidenceId);
        Assert.True(status.Decrypted);
    }

    [Fact]
    public void RoleNaming_IsAtomicAndCannotBeReplayedAsARename()
    {
        var roles = new RoleManager();
        roles.Load([new RoleRow(1, 1, 0, "", "", 0, false, 0, 0, 0, null)]);
        roles.SetActive(1);
        var before = roles.Active();
        Assert.False(roles.CheckNaming(EnmGender.Male, "Alice"u8, ""u8, Assets.RoleNaming).AllOk);
        Assert.Equal(before, roles.Active());
        Assert.False(roles.IsDirty);
        Assert.True(roles.CheckNaming(EnmGender.Male, "Alice"u8, "Smith"u8, Assets.RoleNaming).AllOk);
        roles.Refresh(new RoleRow(1, 1, 0, "Alice", "Smith", (int)EnmGender.Male, true, 1, 0, 0, null));
        Assert.True(roles.Active()!.Initialized);
        Assert.False(roles.CheckNaming(EnmGender.Female, "Other"u8, "Name"u8, Assets.RoleNaming).AllOk);
        Assert.Equal("Alice", roles.Active()!.Name);
        Assert.False(roles.IsDirty);
    }
}
