using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;
using Xunit.Abstractions;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
[Trait("Category", "AuditRound2")]
public sealed class AuditRound2CombatTests(BundledGameplayFixture fixture, ITestOutputHelper output)
{
    private GameData Assets => fixture.Data;

    private Player Fresh()
    {
        var player = new Player(1, Assets);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        return player;
    }

    private PWantedPosterNPC EnterWantedBattle(Player player)
    {
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        return WantedScenario.FirstBattle(player);
    }

    [Fact]
    public void CollectionWithGuaranteedDrops_CreditsRewardsBeforeDestroyingTheNode()
    {
        const uint collectionId = 202;
        var player = Fresh();
        var now = DateTimeOffset.UtcNow;
        var config = Assets.Collections.Get(collectionId)!;
        Assert.True(config.AutoDestroy);
        Assert.False(Assets.Collections.Respawn(collectionId).ResetsEver);
        // Chest 202 draws collection 13010 in its first group.
        var expected = Assets.Collections.Rewards(13010, new Random(1));
        Assert.Equal(new[] { new ItemGrant(770002, 20), new ItemGrant(11201003, 2), new ItemGrant(12240001, 2),
            new ItemGrant(1, 4000), new ItemGrant(770004, 40) }, expected);
        var before = expected.ToDictionary(g => g.ItemId, g => player.OwnedItemCount(g.ItemId));
        var experienceBefore = player.Progress.TeamExp;
        var placed = fixture.Placements.First(row => row.TemplateId == collectionId && row.CollectUnlockType == 0);
        Assert.Equal(0, player.Map.BeginEnter(placed.BlockId, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        var node = player.CollectionData(Assert.Single(player.GetCollections([placed.BlockId], false, now), n => n.UniqId == placed.Id).UniqId)!;
        Assert.True(player.Map.SyncPosition((node.Location.X, node.Location.Y, node.Location.Z)));

        var result = player.Collect(node.UniqId, ENU_COLLECTION_OP.EnCollectionOpCollect, now);

        Assert.Equal(0, result.Code);
        Assert.NotNull(result.Outcome);
        Assert.Equal(EnmCollectionStatus.EcsDestroyed, result.Outcome.Item.Status);
        output.WriteLine($"Chest {collectionId}: collected and destroyed, credited {result.Outcome.Delivery.Credited.Count} reward lines.");
        foreach (var grant in expected)
        {
            var actual = player.OwnedItemCount(grant.ItemId) - before[grant.ItemId];
            output.WriteLine($"Item {grant.ItemId}: expected increase {grant.Count}, actual increase {actual}.");
        }
        foreach (var grant in expected)
        {
            if (Assets.Items.TeamExpOf(grant.ItemId) is {} perItem)
            {
                Assert.Equal(perItem * grant.Count, result.Outcome.Delivery.TeamExpFromItems);
                Assert.True(player.Progress.TeamExp > experienceBefore || player.Progress.TeamLevel > 1);
            }
            else
                Assert.Equal(before[grant.ItemId] + grant.Count, player.OwnedItemCount(grant.ItemId));
        }
    }

    [Fact]
    public void WantedFallenTeam_FreeRecoveryCannotBypassUnaffordablePaidRevival()
    {
        var player = Fresh();
        Assert.NotEqual(0, player.WantedRecover());
        var npc = EnterWantedBattle(player);
        var eventId = player.Wanted.CurrentEventId;
        Assert.Equal((uint)WantedNpcType.NormalBattle, npc.NpcType);
        Assert.True(Assets.Wanted.ReviveCost(0, 1) > 0);
        Assert.Equal(0u, player.Wanted.CoinsCurrent);
        var members = player.CurrentTeamMembers();
        Assert.NotEmpty(members);
        WantedScenario.StartBattle(player, npc.Params);
        var report = new CSLeaveBattle {
            BattleType = EBattleType.EnmBattleTypeWanted,
            BattleFieldId = npc.Params,
            BattleUid = player.CurrentBattle!.Uid, BattlePlayId = npc.Params,
            BattleResult = EBattleResultType.EnmBattleResultTypeDeadFail,
            CharacterData = { members.Select(id => new CharacterAttribInfo {
                InstId = id, CurrentHp = 0, PermanentLiquid = 0
            }) }
        };
        Assert.Equal(0, player.LeaveBattle(report).Result);
        foreach (var id in members) player.Characters.SetHp(id, 0);
        Assert.NotEqual(0, player.BuyWantedRevive(members));

        var recovered = player.WantedRecover() == 0;

        output.WriteLine($"Defeated wanted event {eventId} (battle NPC): paid revival unaffordable, free recovery accepted={recovered}, revive count={player.Wanted.ReviveCount}, vouchers={player.Wanted.CoinsCurrent}.");
        output.WriteLine($"HP after free recovery: {string.Join(", ", members.Select(player.TeamCharacterHp))}.");
        Assert.False(recovered);
        Assert.All(members, id => Assert.Equal(0, player.TeamCharacterHp(id)));
    }

    [Fact]
    public void WantedBattleForAnotherField_CannotCompleteTheCurrentEvent()
    {
        var player = Fresh();
        var npc = EnterWantedBattle(player);
        var eventId = player.Wanted.CurrentEventId;
        Assert.Equal((uint)WantedNpcType.NormalBattle, npc.NpcType);
        const uint invalidField = uint.MaxValue;
        Assert.NotEqual(invalidField, npc.Params);
        // The production EnterBattle handler delegates directly to this manager.
        var entry = player.Battles.Enter(new(EBattleType.EnmBattleTypeWanted, invalidField, 123, default, false, false));
        if (entry != 0) return; // Rejecting the foreign field at entry also prevents the bug.
        Assert.Equal(0, player.Battles.Start(EBattleType.EnmBattleTypeWanted, invalidField, 0));

        var result = player.LeaveBattle(new CSLeaveBattle {
            BattleType = EBattleType.EnmBattleTypeWanted,
            BattleFieldId = invalidField,
            BattleInstId = 123,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        });

        output.WriteLine($"Wanted event {eventId} requires battlefield {npc.Params}, submitted {invalidField}: completed={result.WantedStepCompleted}, reward lines={result.WantedReward.Credited.Count}.");
        Assert.False(result.WantedStepCompleted);
        Assert.False(player.Wanted.IsEventComplete(eventId));
    }

    [Fact]
    public void WantedBattleForConfiguredField_CompletesTheCurrentEvent()
    {
        var player = Fresh();
        var npc = EnterWantedBattle(player);
        var eventId = player.Wanted.CurrentEventId;
        WantedScenario.StartBattle(player, npc.Params);

        var result = player.LeaveBattle(new CSLeaveBattle {
            BattleType = EBattleType.EnmBattleTypeWanted,
            BattleFieldId = npc.Params,
            BattleUid = player.CurrentBattle!.Uid, BattlePlayId = npc.Params,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        });

        Assert.Equal(0, result.Result);
        Assert.True(result.WantedStepCompleted);
        Assert.True(player.Wanted.IsEventComplete(eventId));
    }

    [Fact]
    public void WantedPaidRevival_ConsumesVouchersAndAReviveAttempt()
    {
        var player = Fresh();
        EnterWantedBattle(player);
        var members = player.CurrentTeamMembers();
        foreach (var member in members) player.SetTeamCharacterVitals(member, hp: 0, liquid: 0);
        var cost = Assets.Wanted.ReviveCost(0, (uint)members.Count)!.Value;
        Assert.True(cost > 0);
        player.Wanted.CreditCoins(cost);

        Assert.Equal(0, player.BuyWantedRevive(members));

        Assert.Equal(0u, player.Wanted.CoinsCurrent);
        Assert.Equal((uint)members.Count, player.Wanted.ReviveCount);
        Assert.All(members, member => Assert.True(player.TeamCharacterHp(member) > 0));
    }

    [Fact]
    public void WantedRecovery_RequiresAnUnfinishedRecoveryEncounterAndNoActiveBattle()
    {
        var player = Fresh();
        var battle = EnterWantedBattle(player);
        WantedScenario.StartBattle(player, battle.Params);
        WantedScenario.AtRoom(Assets, player.Wanted, 4, 15);
        Assert.Contains(player.Wanted.Npcs(), n => Assets.Wanted.Npc(n.Id)!.NpcType == (uint)WantedNpcType.RecoverHp);
        var member = player.CurrentTeamMembers().First();
        player.SetTeamCharacterVitals(member, hp: 1);
        Assert.NotEqual(0, player.WantedRecover());
        Assert.Equal(1, player.TeamCharacterHp(member));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleType = EBattleType.EnmBattleTypeWanted, BattleFieldId = battle.Params,
            BattleUid = player.CurrentBattle!.Uid, BattlePlayId = battle.Params, BattleResult = EBattleResultType.EnmBattleResultTypeDeadFail
        }).Result);
        Assert.Equal(0, player.WantedRecover());
        Assert.Equal(player.TeamCharacterMaxHp(member), player.TeamCharacterHp(member));
        var recovered = player.Wanted.CaptureRun()!;
        Assert.True(recovered.Current.Recovered);
        player.Wanted.Load([], recovered);
        Assert.NotEqual(0, player.WantedRecover());
    }
}
