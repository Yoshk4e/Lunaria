using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class LockedChestTests(QuestGameplayFixture fixture)
{
    private const ulong QuestChest = 102026;
    private const uint Quest = 9021;
    private const ulong LastStep = 902102;
    private const ulong LastAction = 90210200;
    private const ulong PatrolChest = 100001;
    private const uint Patrol = 11230701;
    private const ulong PickedDoor = 620301;
    private const ulong PickedChest = 103012;

    private PWorldCollectObjTable Placed(ulong id) => fixture.Data.Collections.WorldObject(id)!;

    private Player NextTo(ulong chest)
    {
        var at = Placed(chest);
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Map.Load(at.BlockId, 0, [], [], ((int)at.PosX, (int)at.PosY, (int)at.PosZ));
        return player;
    }

    private EnmCollectionStatus Listed(Player player, ulong chest) =>
        player.GetCollections([Placed(chest).BlockId], skipDynamic: false, player.UtcNow).Single(item => item.UniqId == chest).Status;

    private static void LoadQuest(Player player, ulong step) =>
        player.Tasks.Load([(TaskAssets.POIQuest, Quest, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

    private static IEnumerable<OneCollectionData> Pushed(IEnumerable<object> messages) =>
        messages.OfType<SCCollectionDataNtf>().SelectMany(ntf => ntf.NtfList);

    [Fact]
    public void FinishingTheStepOpensTheQuestChest()
    {
        var player = NextTo(QuestChest);
        LoadQuest(player, LastStep);
        player.DrainGameplayChanges();
        Assert.Equal(EnmCollectionStatus.EcsLock, Listed(player, QuestChest));
        Assert.NotEqual(0, player.Collect(QuestChest, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);

        Assert.Equal(0, player.ReportTaskAction(TaskAssets.POIQuest, LastAction, 1).Code);

        var pushed = Assert.Single(Pushed(player.DrainGameplayChanges()), item => item.UniqId == QuestChest);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, pushed.Status);
        Assert.Equal(0, player.Collect(QuestChest, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);
        Assert.Equal(EnmCollectionStatus.EcsDestroyed, Listed(player, QuestChest));
    }

    [Fact]
    public void QuestFinishedEarlierOpensItsChestWhenListed()
    {
        var player = NextTo(QuestChest);
        player.Tasks.Load([], [(TaskAssets.POIQuest, Quest)]);

        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(player, QuestChest));
    }

    [Fact]
    public void OpenedChestStaysOpenWhenItsQuestRestarts()
    {
        var player = NextTo(QuestChest);
        player.Tasks.Load([], [(TaskAssets.POIQuest, Quest)]);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(player, QuestChest));

        var restored = NextTo(QuestChest);
        LoadQuest(restored, fixture.Data.Tasks.FirstStep(TaskAssets.POIQuest, Quest));
        restored.Collections.Load(player.Collections.Entries.Values.Select(node =>
            (node.Uniq, node.Cfg, (int)node.Status, node.StatusTime, node.Block, (node.X, node.Y, node.Z))));

        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(restored, QuestChest));
    }

    [Fact]
    public void DefeatingThePatrolOpensItsChest()
    {
        var player = NextTo(PatrolChest);
        const uint field = 109100401;
        Assert.Equal(EnmCollectionStatus.EcsLock, Listed(player, PatrolChest));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypePatrol, BattleFieldId = field, BattlePlayId = field
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypePatrol, BattleFieldId = field
        }));

        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypePatrol, BattleFieldId = field,
            BattlePlayId = field, BattleInstId = Patrol, MonsterFromType = EnmMonsterFromType.EmonsterFromTable,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        });

        Assert.Equal(0, outcome.Result);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect,
            Assert.Single(Pushed(outcome.Notifications), item => item.UniqId == PatrolChest).Status);

        Assert.True(player.Battles.ResetMonster(Patrol));
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(player, PatrolChest));
    }

    [Theory]
    [InlineData(PickedDoor)]
    [InlineData(PickedChest)]
    public void PickingTheLockOpensItsObject(ulong id)
    {
        var player = NextTo(id);
        var instance = (uint)Placed(id).UnlockParam[0];
        player.DrainGameplayChanges();
        Assert.Equal(EnmCollectionStatus.EcsLock, Listed(player, id));
        Assert.NotEqual(0, player.Collect(id, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);

        player.LockPickingAction(new CSLockPickingActionReq { LockInstanceId = instance, IsSuccess = false });
        Assert.Empty(Pushed(player.DrainGameplayChanges()));
        Assert.Equal(EnmCollectionStatus.EcsLock, Listed(player, id));

        Assert.Equal(0, player.LockPickingAction(new CSLockPickingActionReq { LockInstanceId = instance, IsSuccess = true }).Result);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect,
            Assert.Single(Pushed(player.DrainGameplayChanges()), item => item.UniqId == id).Status);
        Assert.Equal(0, player.Collect(id, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);
        Assert.NotEqual(EnmCollectionStatus.EcsLock, Listed(player, id));
    }

    [Fact]
    public void BrokenPinLetsTheClientTryAgain()
    {
        var player = NextTo(PickedChest);
        var instance = (uint)Placed(PickedChest).UnlockParam[0];
        var before = player.LockPickingData().Info.PinInfo;

        var broken = player.LockPickingAction(new CSLockPickingActionReq {
            LockInstanceId = instance,
            DurabilityConsume = before.Durability,
            IsSuccess = false
        });

        Assert.Equal(0, broken.Result);
        Assert.False(broken.IsSuccess);
        Assert.Equal(before.Count - 1, broken.Info.PinInfo.Count);
        Assert.Equal(before.MaxDurability, broken.Info.PinInfo.Durability);
        Assert.Equal(EnmCollectionStatus.EcsLock, Listed(player, PickedChest));

        var retried = player.LockPickingAction(new CSLockPickingActionReq { LockInstanceId = instance, IsSuccess = true });
        Assert.Equal(0, retried.Result);
        Assert.True(retried.IsSuccess);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(player, PickedChest));
    }

    [Fact]
    public void FirstPickAwardsSkillPointsOnce()
    {
        var player = NextTo(PickedChest);
        var instance = (uint)Placed(PickedChest).UnlockParam[0];
        var difficulty = fixture.Data.LockPicking.Instance(instance)!.Difficulty;
        var awarded = fixture.Data.Policy.LockPickingExperience[difficulty];
        var nextLevel = fixture.Data.LockPicking.Levels[1];
        var pointsAtNextLevel = nextLevel.TalentPointReward + fixture.Data.LockPicking.SupplementalPoints(nextLevel.ExpRequired);
        var start = nextLevel.ExpRequired - awarded;
        player.LockPicking.Load(player.LockPicking.Save with { Experience = start });
        const WorldSkillTreeKind tree = WorldSkillTreeKind.LockPicking;

        var request = new CSLockPickingActionReq { LockInstanceId = instance, DurabilityConsume = 1 };
        Assert.False(player.LockPickingAction(request).IsSuccess);
        Assert.Equal(start, player.LockPicking.Save.Experience);
        Assert.Equal(0u, player.WorldSkills.Points(tree));

        request.IsSuccess = true;
        Assert.True(player.LockPickingAction(request).IsSuccess);
        Assert.Equal(nextLevel.ExpRequired, player.LockPicking.Save.Experience);
        Assert.Equal(pointsAtNextLevel, player.WorldSkills.Points(tree));

        var completed = player.LockPicking.Save;
        player.LockPicking.Load(completed);
        Assert.True(player.LockPickingAction(request).IsSuccess);
        Assert.Equal(completed.Experience, player.LockPicking.Save.Experience);
        Assert.Equal(completed.Durability, player.LockPicking.Save.Durability);
        Assert.Equal(pointsAtNextLevel, player.WorldSkills.Points(tree));
    }

    [Fact]
    public void LockpickingEarnsPointsBetweenLevels()
    {
        var player = NextTo(PickedChest);
        player.LockPicking.Load(player.LockPicking.Save with { Experience = 36 });

        player.WorldSkillData();

        Assert.Equal(1u, player.LockPickingData().Info.Level);
        Assert.Equal(1u, player.WorldSkills.Points(WorldSkillTreeKind.LockPicking));
    }

    [Fact]
    public void MaxLevelFundsAllRanksAfterReload()
    {
        const WorldSkillTreeKind tree = WorldSkillTreeKind.LockPicking;
        var player = NextTo(PickedChest);
        var levels = fixture.Data.LockPicking.Levels;
        var nativePoints = (uint)levels.Sum(level => (long)level.TalentPointReward);
        var treeCost = (uint)fixture.Data.WorldSkills.TotalPointCost(tree);
        player.LockPicking.Load(player.LockPicking.Save with { Experience = levels[^1].ExpRequired });
        player.WorldSkills.AddPoints(tree, nativePoints);

        player.WorldSkillData();
        Assert.Equal(treeCost, player.WorldSkills.Points(tree));

        var restored = NextTo(PickedChest);
        restored.LockPicking.Load(player.LockPicking.Save);
        restored.WorldSkills.Load(player.WorldSkills.Save);
        restored.WorldSkillData();
        Assert.Equal(treeCost, restored.WorldSkills.Points(tree));
    }

    [Fact]
    public void EveryLockpickingObjectStartsLocked()
    {
        var player = new Player(1, fixture.Data);
        var objects = Enumerable.Range(30001, 15)
            .SelectMany(instance => fixture.Data.Collections.LockedObjects(CollectUnlockType.LockPicking, (ulong)instance)).ToArray();

        Assert.Equal(16, objects.Length);
        Assert.All(objects, row => Assert.Equal(EnmCollectionStatus.EcsLock, player.CollectionData(row.Id)!.Status));
    }

    [Fact]
    public void LockPickedEarlierOpensItsObjectWhenListed()
    {
        var player = NextTo(PickedDoor);
        player.LockPicking.Load(player.LockPicking.Save with { CompletedLocks = [(uint)Placed(PickedDoor).UnlockParam[0]] });

        Assert.Equal(EnmCollectionStatus.EcsCanCollect, Listed(player, PickedDoor));
    }
}
