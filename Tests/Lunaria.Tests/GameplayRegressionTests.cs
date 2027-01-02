using System.Text.Json;
using Lunaria.Game.Characters;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[CollectionDefinition("bundled-gameplay", DisableParallelization = true)]
public sealed class BundledGameplayCollection : ICollectionFixture<BundledGameplayFixture>;

public sealed class BundledGameplayFixture
{
    public BundledGameplayFixture()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "assets", "tables")))
            directory = directory.Parent;
        Root = Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("Bundled assets/tables not found"), "assets");
        Data = new GameData(Root);
        Data.StartAsync(default).GetAwaiter().GetResult();
        Placements = Rows("P_WorldCollectObjTable")
            .Select(row => Data.Collections.WorldObject(row.GetProperty("id").GetUInt64())!).ToArray();
    }

    private GameData? _legacyScenarios;
    public GameData LegacyScenarios => _legacyScenarios ??= Support.AssetCopy.LoadLegacyScenarios(Root);

    public IReadOnlyList<PWorldCollectObjTable> Placements { get; }
    public GameData Data { get; }
    public string Root { get; }

    public JsonElement[] Rows(string table)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "tables", table + ".json")));
        return document.RootElement.EnumerateObject().Single().Value.EnumerateObject().Select(p => p.Value.Clone()).ToArray();
    }
}

[Collection("bundled-gameplay")]
public sealed class GameplayRegressionTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void Break_ChargesTheRowOfTheCurrentBreakLevel_AsTheClientShowsIt()
    {
        // The cost comes from the current break row and the level cap comes from the next.
        var character = fixture.Data.Characters.NextBreak(1001, 0)!;
        Assert.Equal((1u, 30u, 1u, 6000u), (character.BreakLevel, character.MaxLevel, character.NeedWorldLevel, character.CostCurrency));
        Assert.Equal([new ItemGrant(11740004, 1), new ItemGrant(41030001, 3), new ItemGrant(14020001, 3)], character.CostItems);
        Assert.Null(fixture.Data.Characters.NextBreak(1001, breakLevel: 6));

        var motive = fixture.Data.Motives.NextBreak(12051001, 0)!;
        Assert.Equal((1u, 30u, 1u, 4000u), (motive.BreakLevel, motive.MaxLevel, motive.NeedWorldLevel, motive.CostCurrency));
        Assert.Equal([new ItemGrant(11401001, 8)], motive.CostItems);
    }

    [Fact]
    public void Attributes_StackLevelBreakTalentsAndMotive_LikeTheClientFormula()
    {
        // Level 30 at break 1, two ATK nodes and a level 10 motive.
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Skills.GrantStarter(player.Characters);
        var munin = player.Characters.All.Single(c => c.CharacterId == 1001);
        player.Characters.Load([munin with { Level = 30, BreakLevel = 1 }]);
        var motive = player.Motives.Add(player.Guid, 12031001, 1).UniqId;
        player.Motives.Load([player.Motives.Get(motive)! with { Level = 10 }]);
        player.Skills.Load(player.Skills.SkillGroups(),
            [(munin.InstId, new TalentState().WithNode(new(0, 1, 0)).WithNode(new(1, 1, 0)).WithNode(new(2, 1, 0)).WithNode(new(3, 1, 0))
                .WithNode(new(6, 1, 0)).WithNode(new(7, 1, 0)))], player.Characters);
        Assert.Equal(0, player.EquipMotive(motive, munin.InstId));
        var attr = fixture.Data.Inside.Attr;
        PBAttribDataElem Attr(int id) => player.Characters.AttribData(munin.InstId).AttribData.Single(a => a.AttribType == id);

        // Level template 31 and motive template 10 use basis points for growth.
        Assert.Equal(7056 * 2833 + 1320 * 1746, Attr(attr.Maxhp).FinalValue());
        Assert.Equal(347 * 6550, Attr(attr.Def).FinalValue());
        Assert.Equal(500, Attr(attr.AtkCriticalChance).FinalValue());
        Assert.Equal(5000, Attr(attr.AtkCriticalDamage).FinalValue());
        Assert.Equal(Attr(attr.Maxhp).FinalValue() / 10000 * 10000, Attr(attr.Hp).FinalValue());

        const int attack = 428 * 4354 + 231 * 1771;
        Assert.Equal(attack, Attr(attr.Atk).TotalBase);
        Assert.Equal(attack + attack * 1120L / 10000, Attr(attr.Atk).FinalValue());
    }

    private GameData Assets => fixture.Data;

    private Player Fresh(GameData? data = null)
    {
        var player = new Player(sessionId: 1, data ?? Assets);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        return player;
    }

    private PTaskActionsTyped AtAction(Player player, ulong actionId, uint type = TaskAssets.QuestMain)
    {
        var action = Assets.Tasks.Action(type, actionId)!;
        var step = Assets.Tasks.StepOfAction(type, actionId);
        var task = Assets.Tasks.TaskOfStep(type, step);
        Assert.NotEqual(expected: 0u, task);
        player.Tasks.Load([(type, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        return action;
    }

    [Fact]
    public void OpenWorldEntry_SettlesInstantMarkers_EnvironmentLandsInEntryReply()
    {
        var player = Fresh();
        player.Tasks.Load(
            [(TaskAssets.QuestMain, TaskAssets.LoginMarkerTaskId, 101004001, Array.Empty<(ulong, uint, uint)>().AsEnumerable())],
            []);
        player.Map.BeginEnter(211001001001, 0);
        player.Map.FinishEnter();

        _ = player.SettleMapArrival(211001001001);

        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, TaskAssets.LoginMarkerTaskId));
        Assert.Equal((WeatherType)3, player.CurrentWeather);
        Assert.Equal(1020u, player.GameTimeMinutes);

        Assert.DoesNotContain(
            player.SettleMapArrival(211001001001).SelectMany(o => o.AllNotifications),
            n => n is SCGameTimeSlipNtf);
    }

    [Fact]
    public void CharacterExperience_OverCapPays_AlreadyCappedPaysNothing()
    {
        var player = Fresh();
        var id = player.Characters.All.First().InstId;
        player.Wallet.Credit(player.Wallet.CoinMoneyType, 10_000_000);
        player.Bag.Add(itemId: 11201001, count: 1000);
        var result = player.LevelUpCharacter(id, [new ItemGrant(ItemId: 11201001, Count: 1000)]);
        Assert.Equal(expected: 0, result.Code);
        Assert.Equal(player.Characters.LevelCap(id), player.Characters.Get(id)!.Level);
        Assert.NotEmpty(result.Recycle);
        Assert.All(result.Recycle, grant => Assert.Equal(grant.Count, player.Bag.CountOf(grant.ItemId)));
        var refunded = player.Bag.CountOf(11201001);
        var balance = player.Wallet.Coin;
        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCCharacterUpdateNtf>());
        Assert.Equal(player.Characters.ToCharacterData(player.Characters.Get(id)!), Assert.Single(update.Characters));
        player.Bag.Add(itemId: 11201001, count: 1);
        Assert.NotEqual(expected: 0, player.LevelUpCharacter(id, [new ItemGrant(ItemId: 11201001, Count: 1)]).Code);
        Assert.Equal(refunded + 1, player.Bag.CountOf(11201001));
        Assert.Equal(balance, player.Wallet.Coin);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void Healing_AllCharactersAndFullHealthItems()
    {
        var player = Fresh();

        var extra = fixture.Rows("P_CharacterTable").Select(r => r.GetProperty("id").GetUInt32())
            .First(id => player.Characters.InstanceOf(id) is null);
        player.Characters.Add(player.Guid, extra);
        var ids = player.Characters.All.Take(2).Select(c => c.InstId).ToArray();

        foreach (var id in ids)
        {
            player.Characters.SetHp(id, value: 1);
        }
        Assert.Equal(expected: 2, player.Characters.HealAll().Count);
        Assert.All(ids, id => Assert.Equal(player.Characters.MaxHp(id), player.Characters.Hp(id)));
        player.Bag.Add(itemId: 21206001, count: 1);
        var used = player.UseItem(itemId: 21206001, count: 1, [ids[0]]);
        Assert.Equal(expected: 0u, used.Used);
        Assert.Equal(expected: 1u, player.Bag.CountOf(21206001));
    }

    [Fact]
    public void Grants_RespectManualUseAndEveryCopy()
    {
        var player = Fresh();
        var stamina = player.Progress.Stamina;

        player.GrantRewards([
            new ItemGrant(ItemId: 21308001, Count: 3), new ItemGrant(ItemId: 12031001, Count: 3), new ItemGrant(ItemId: 60100001, Count: 3)
        ], EnmItemReason.EnmItemChangeNormal);
        Assert.Equal(stamina, player.Progress.Stamina);
        Assert.Equal(expected: 3u, player.Bag.CountOf(21308001));
        Assert.Equal(expected: 3, player.Motives.Count);
        Assert.Equal(3 * 10_000, player.Wallet.Balance(1));
        Assert.Equal(3u * 10, player.Bag.CountOf(21100002));
    }

    [Fact]
    public void Progression_LoadPreservesLevel_AndExperienceCrossesEarnedWorldTier()
    {
        var player = Fresh();
        player.Progress.QuestGate = _ => true;
        player.Progress.Load(teamLevel: 35, teamExp: 0, satiety: 0, stamina: 0, DateTimeOffset.UtcNow);
        Assert.Equal(expected: 35u, player.Progress.TeamLevel);
        player.Progress.Load(teamLevel: 19, teamExp: 0, satiety: 0, stamina: 0, DateTimeOffset.UtcNow);
        var exp = Assets.Progression.TeamExpToAdvance(19)!.Value + Assets.Progression.TeamExpToAdvance(20)!.Value;
        player.Progress.AddTeamExp(exp);
        Assert.Equal(expected: 21u, player.Progress.TeamLevel);
    }

    [Fact]
    public void HouseIncome_UsesClientFormula_AndPreservesUnclaimedIncomeOnUpgrade()
    {
        var player = Fresh();
        var start = DateTimeOffset.UtcNow.AddHours(-2);
        const uint house = 100100201;
        player.Houses.MarkBought(house, start);
        var expected = 120 * Assets.Houses.IncomePerMinute(house, 1);
        Assert.True(expected > 0);
        Assert.Equal(expected, player.Houses.AccruedIncome(house, start.AddHours(2)));
        Assert.True(player.Houses.UpgradeCost(house) > 0);
        player.Houses.MarkUpgraded(house, start.AddHours(2));
        Assert.Equal(expected, player.Houses.AccruedIncome(house, start.AddHours(2)));
        var result = player.ClaimHouseIncome();
        Assert.Equal(0, result.Code);
        Assert.Equal(expected, Assert.Single(result.Delivery.Credited).Count);
        Assert.Equal(expected, player.Wallet.Balance((int)MoneyType.HouseCoins));
        Assert.False(player.ClaimHouseIncome().Delivery.HasChanges);
    }

    [Fact]
    public void HouseIncome_ClaimKeepsPartialInterval()
    {
        var player = Fresh();
        var start = DateTimeOffset.FromUnixTimeSeconds(1700000000);
        const uint house = 100100201;
        player.Houses.MarkBought(house, start);
        var rate = Assets.Houses.IncomePerMinute(house, 1);
        player.Houses.MarkIncomeClaimed(start.AddSeconds(30));
        Assert.Equal(rate - rate / 2, player.Houses.AccruedIncome(house, start.AddMinutes(1)));
    }

    [Fact]
    public void SignIn_OneAttendancePerUtcDay_IncludingReload()
    {
        var player = Fresh();
        var now = player.UtcNow;
        for (var i = 0; i < 7; i++) player.SignIn.Attend(id => id == 1001, now);
        Assert.Equal(1u, Assert.Single(player.SignIn.Save.Calendars).SignedDays);
        Assert.NotEqual(0, player.SignIn.Claim(1019).Response.Result);
        Assert.Equal(0, player.SignIn.Claim(1001).Response.Result);
        Assert.NotEqual(0, player.SignIn.Claim(1001).Response.Result);
        var restored = Fresh();
        restored.SignIn.Load(player.SignIn.Save);
        Assert.Empty(restored.SignIn.Attend(id => id == 1001, now));
        Assert.Equal(1u, restored.SignIn.AttendanceDays);
        restored.SignIn.Attend(id => id == 1001, now.AddDays(1));
        Assert.Equal(2u, restored.SignIn.AttendanceDays);
    }

    [Fact]
    public void Collections_ListingAndDiscardingDoNotCountAsGathering()
    {
        var player = Fresh();
        var now = DateTimeOffset.UtcNow;
        var block = fixture.Placements[0].BlockId;
        var nodes = player.GetCollections([block], false, now);
        Assert.Empty(player.RecalculateRegionProgress());
        Assert.Empty(player.Collections.Gathered);
        Assert.Empty(player.Collections.Entries);
        Assert.Equal(expected: 0, player.Collections.ApplyDestroyed(nodes[0].UniqId, now).Code);
        Assert.Empty(player.Collections.Gathered);
        Assert.Equal(expected: 0, player.Collections.ApplyCollected(nodes[1].UniqId, now).Code);
        Assert.Contains(Assets.Collections.WorldObject(nodes[1].UniqId)!.TemplateId, player.Collections.Gathered);
        player.GetCollections([block], false, now.AddDays(30));
        Assert.Contains(Assets.Collections.WorldObject(nodes[1].UniqId)!.TemplateId, player.Collections.Gathered);
    }

    [Fact]
    public void Collections_ListThePlacedObjectsTheClientBindsByRowId()
    {
        var player = Fresh();
        var placed = fixture.Placements[0];
        var listed = player.GetCollections([placed.BlockId], false, DateTimeOffset.UtcNow);

        Assert.Equal(Assets.Collections.WorldObjects(placed.BlockId).Count, listed.Count);
        Assert.All(listed, item => {
            Assert.Null(item.Location);
            Assert.Equal(0u, item.CfgId);
            var details = player.CollectionData(item.UniqId)!;
            Assert.Equal(item.UniqId, details.FromId);
            Assert.Equal(EnmCollectionFromType.EcollectFromTable, details.FromType);
            Assert.Equal(placed.BlockId, details.BlockId);
        });
        var first = player.CollectionData(listed.Single(item => item.UniqId == placed.Id).UniqId)!;
        Assert.Equal(placed.TemplateId, first.CfgId);
        Assert.Equal((int)MathF.Round(placed.PosX), first.Location.X);
        Assert.Equal(first.Location, first.FromLocation);
    }

    [Fact]
    public void Collections_ChestsStayOpenedWhileDailyGatherablesComeBackAndArePushed()
    {
        var player = Fresh();
        var now = DateTimeOffset.UtcNow;
        var chest = fixture.Placements
            .First(row => row.CollectUnlockType == 0 && Assets.Collections.Get(row.TemplateId)!.CollectionType == 1
                          && !Assets.Collections.Respawn(row.TemplateId).ResetsEver);
        var daily = fixture.Placements
            .First(row => row.CollectUnlockType == 0 && Assets.Collections.Respawn(row.TemplateId).Kind == RefreshPeriod.Daily);

        Assert.Equal(expected: 0, player.Collections.ApplyCollected(chest.Id, now).Code);
        Assert.Equal(expected: 0, player.Collections.ApplyCollected(daily.Id, now).Code);
        Assert.Null(player.RespawnedCollections(now));

        var pushed = player.RespawnedCollections(now.AddDays(1))!;
        Assert.Equal([daily.Id], pushed.NtfList.Select(item => item.UniqId));
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, pushed.NtfList[0].Status);
        Assert.NotEqual(EnmCollectionStatus.EcsCanCollect, player.Collections.Get(chest.Id)!.Status);
    }

    [Fact]
    public void Collections_LoadDropsRowsThatMatchNoPlacedObject()
    {
        var player = Fresh();
        var placed = fixture.Placements[0];
        var other = fixture.Placements.First(row => row.TemplateId != placed.TemplateId);
        var at = DateTimeOffset.UtcNow;
        player.Collections.Load([
            (placed.Id, placed.TemplateId, (int)EnmCollectionStatus.EcsCollected, at, 0UL, (0, 0, 0)),
            (placed.Id + 1_000_000_000, placed.TemplateId, (int)EnmCollectionStatus.EcsCollected, at, 1UL, (0, 0, 0)),
            (other.Id, placed.TemplateId, (int)EnmCollectionStatus.EcsCollected, at, 1UL, (0, 0, 0))
        ]);

        Assert.Equal([placed.Id], player.Collections.Entries.Keys);
        Assert.Equal(placed.BlockId, player.Collections.Get(placed.Id)!.Block);
    }

    [Fact]
    public void Cases_OpeningGrantsTheCaseEvidence_AndReloadPreservesIt()
    {
        var evidence = Assets.Cases.Evidence(1003u).Select(row => row.Id).Order().ToArray();
        Assert.NotEmpty(evidence);
        var player = Fresh();
        Assert.True(player.Cases.OpenCase(1003, player.UtcNow));
        var opened = Assert.Single(player.Cases.DrainNotifications().OfType<SCCaseReceiveNtf>());
        Assert.Equal(evidence, opened.EvidenceIds);
        Assert.Equal(evidence, player.Cases.States[1003].Evidence);
        var restored = Fresh();
        restored.Cases.Load(player.Cases.States.Values);
        Assert.Equal(evidence, restored.Cases.States[1003].Evidence);
        Assert.Contains(restored.Cases.ToCaseData().ProcessingCase.Single().EvidenceStatus, s => s.EvidenceId == evidence[0]);
    }

    [Fact]
    public void Cases_FinishedPhaseIsSentAsTheLastFinishedStageId()
    {
        var stages = Assets.Cases.Stages.Where(stage => stage.CaseId == 1002).Select(stage => (uint)stage.Id).ToArray();
        Assert.True(stages.Length > 1);
        var player = Fresh();
        foreach (var length in new[] { 0, 1, stages.Length })
        {
            player.Cases.Load([new() { CaseId = 1002, Path = [.. stages.Take(length)] }]);
            Assert.Equal(stages.Take(length).LastOrDefault(), Assert.Single(player.Cases.ToCaseData().ProcessingCase).FinishedPhase);
        }
    }

    private static TeamData WithGems(TeamData team, params (int Member, uint GemSlot, uint GemId)[] gems)
    {
        var copy = team.Clone();
        foreach (var member in copy.MemberData) member.GemSlots.Clear();
        foreach (var (index, slot, gem) in gems)
            copy.MemberData[index].GemSlots.Add(new GemSlotData { GemSlotId = slot, GemItemid = gem, GemState = EnmGemStatus.Valid });
        return copy;
    }

    [Fact]
    public void Gems_EquipAndRoundTripThroughTheTeamAndTheSave()
    {
        var player = Fresh();
        player.Progress.Load(20, 0, 0, 240, player.UtcNow);
        player.Bag.Add(itemId: 21501018, count: 1);
        player.Bag.Add(itemId: 21501019, count: 1);
        var team = player.Teams.ToTeamData(player.Teams.CurrentTeam()!);

        // Two gems cost 1 + 2, the entire world level 2 budget.
        var update = player.UpdateTeam(WithGems(team, (0, 1, 21501018), (0, 3, 21501019)));
        Assert.Equal(0, update.Result);
        var slots = update.TeamData.MemberData[0].GemSlots;
        Assert.Equal([(1u, 21501018u), (3u, 21501019u)], slots.Select(s => (s.GemSlotId, s.GemItemid)));
        Assert.All(slots, s => Assert.Equal(EnmGemStatus.Valid, s.GemState));

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = Fresh();
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
        Assert.Equal(slots, restored.Teams.ToTeamData(restored.Teams.CurrentTeam()!).MemberData[0].GemSlots);

        Assert.Equal(0, player.UpdateTeam(WithGems(team)).Result);
        Assert.Empty(player.Teams.CurrentTeam()!.Members[0].Gems);
    }

    [Fact]
    public void Gems_RepeatedSlotIdsRejectTheWholeUpdate()
    {
        var player = Fresh();
        player.Bag.Add(itemId: 21501018, count: 1);
        player.Bag.Add(itemId: 21501019, count: 1);
        var team = player.Teams.ToTeamData(player.Teams.CurrentTeam()!);
        Assert.Equal(0, player.UpdateTeam(WithGems(team, (0, 2, 21501018))).Result);
        var before = player.Teams.ToTeamData(player.Teams.CurrentTeam()!);
        player.Teams.ClearDirty();

        foreach (var firstGem in new uint[] { 0, 21501018 })
        {
            var update = player.UpdateTeam(WithGems(team, (0, 1, firstGem), (0, 1, 21501019)));
            Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemSizeNotMatch, update.Result);
            Assert.Equal(before, update.TeamData);
            Assert.Equal(before, player.Teams.ToTeamData(player.Teams.CurrentTeam()!));
            Assert.False(player.Teams.IsDirty);
        }
    }

    [Fact]
    public void Gems_UseEarnedWorldLevelBudgetAfterSelectingALowerLevel()
    {
        var player = Fresh();
        player.Bag.Add(itemId: 21501018, count: 1);
        player.Bag.Add(itemId: 21501019, count: 1);
        var proposed = WithGems(player.Teams.ToTeamData(player.Teams.CurrentTeam()!),
            (0, 1, 21501018), (0, 2, 21501019));
        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemCostNotEnough, player.UpdateTeam(proposed).Result);

        player.Progress.QuestGate = _ => true;
        player.Progress.Load(20, 0, 0, 240, DateTimeOffset.UtcNow);
        Assert.Equal(2u, player.Progress.EarnedWorldLevel);
        Assert.Equal(0, player.Progress.SelectWorldLevel(1).Result);
        Assert.Equal(1u, player.Progress.WorldLevel);

        var update = player.UpdateTeam(proposed);
        Assert.Equal(0, update.Result);
        Assert.Equal(proposed.MemberData[0].GemSlots, update.TeamData.MemberData[0].GemSlots);
    }

    [Fact]
    public void Gems_RejectUnownedUnknownDuplicateOutOfRangeAndOverBudget()
    {
        var player = Fresh();
        player.Bag.Add(itemId: 21501018, count: 1);
        player.Bag.Add(itemId: 21501019, count: 1);
        player.Bag.Add(itemId: 21501020, count: 1);
        var team = player.Teams.ToTeamData(player.Teams.CurrentTeam()!);

        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemNotOwned, player.UpdateTeam(WithGems(team, (0, 1, 21501021))).Result);
        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemNotExist, player.UpdateTeam(WithGems(team, (0, 1, 999))).Result);
        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemDuplicate,
            player.UpdateTeam(WithGems(team, (0, 1, 21501018), (0, 2, 21501018))).Result);
        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemSizeNotMatch, player.UpdateTeam(WithGems(team, (0, 4, 21501018))).Result);
        // Three gems cost 7 and the starting budget is 1.
        Assert.Equal((int)EnmTextCode.EnmTextCharacterTeamGemCostNotEnough,
            player.UpdateTeam(WithGems(team, (0, 1, 21501018), (0, 2, 21501019), (0, 3, 21501020))).Result);

        Assert.All(player.Teams.CurrentTeam()!.Members, m => Assert.Empty(m.Gems));
    }

    [Theory]
    [InlineData(21501011u, 1)]
    [InlineData(21501010u, 2)]
    [InlineData(21501009u, 3)]
    public void Gems_ElementStatusFollowsTeamCompositionAndSaveReload(uint gemId, int requiredFireMembers)
    {
        var player = Fresh(fixture.LegacyScenarios);
        player.Bag.Add(gemId, 1);
        var team = player.Teams.ToTeamData(player.Teams.CurrentTeam()!);
        Assert.Equal(1001u, Assert.Single(team.MemberData).CharacterId); // Gravitas, not Ignis.
        var update = player.UpdateTeam(WithGems(team, (0, 1, gemId)));
        Assert.Equal(0, update.Result);
        Assert.Equal(EnmGemStatus.Invalid, Assert.Single(update.TeamData.MemberData[0].GemSlots).GemState);

        uint[] fireCharacters = [1004, 1501, 1504];
        for (var i = 0; i < requiredFireMembers; i++)
        {
            var granted = player.Characters.Add(player.Guid, fireCharacters[i]);
            Assert.Equal(0, granted.Code);
            team = update.TeamData.Clone();
            team.MemberData.Add(new TeamMemberData {
                MemberSlotId = (uint)i + 2, InstId = granted.InstId, CharacterId = fireCharacters[i]
            });
            update = player.UpdateTeam(team);
            Assert.Equal(0, update.Result);
            Assert.Equal(i + 1 == requiredFireMembers ? EnmGemStatus.Valid : EnmGemStatus.Invalid,
                Assert.Single(update.TeamData.MemberData[0].GemSlots).GemState);
        }

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = Fresh(fixture.LegacyScenarios);
        restored.Characters.Load(player.Characters.All);
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
        team = restored.Teams.ToTeamData(restored.Teams.CurrentTeam()!);
        Assert.Equal(EnmGemStatus.Valid, Assert.Single(team.MemberData[0].GemSlots).GemState);

        // An earlier VALID status from the client cannot keep a gem active after its requirement is lost.
        team.MemberData.RemoveAt(team.MemberData.Count - 1);
        update = restored.UpdateTeam(team);
        Assert.Equal(0, update.Result);
        var slot = Assert.Single(update.TeamData.MemberData[0].GemSlots);
        Assert.Equal(gemId, slot.GemItemid);
        Assert.Equal(EnmGemStatus.Invalid, slot.GemState);
    }

    [Fact]
    public void WantedShop_WithoutRunRejectsWithoutCharging()
    {
        var player = Fresh();
        player.Wallet.Credit((int)MoneyType.ThoughtSand, amount: 1000);
        Assert.NotEqual(expected: 0, player.BuyWantedShopGood(shopId: 1001, goodsId: 10001, buyCount: 1).Result);
        Assert.Equal(expected: 1000, player.Wallet.Balance((int)MoneyType.ThoughtSand));
    }

    [Fact]
    public void Wanted_AllDifficultyRoutesFinish_AndFirstRewardsDoNotRepeat()
    {
        var player = Fresh();
        var entries = Assets.Wanted.AllPosters.SelectMany(Assets.Wanted.EntriesOf).ToArray();
        Assert.NotEmpty(entries);

        foreach (var entry in entries)
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                player.Wanted.Enter(entry.Id, player.Characters.All.Select(c => c.CharacterId).ToArray());
                FinishWanted(player);
                var result = player.Wanted.Over();
                Assert.Equal(expected: 0, result.Result);

                Assert.True(result.Settlement.Victory);
                Assert.Equal((uint)attempt + 1, result.Settlement.FinishCount);
                if (attempt == 0) Assert.NotEmpty(result.Settlement.AwardFirst);
                else Assert.Empty(result.Grants);
            }
        }
    }

    private void FinishWanted(Player player)
    {
        for (var guard = 0; guard < 100; guard++)
        {
            var run = player.Wanted.CaptureRun()!;
            if (run.Step == run.MaxStep && run.Current.Status == EnmWantedStepStatus.EnmWssFinished) return;

            var row = Assets.Wanted.Event(run.Current.EventId);
            Assert.NotNull(row);
            Assert.NotEqual(expected: 0u, run.Current.EventId);

            if (!run.Current.EventDone)
            {
                var completed = row.WantedEventType switch {
                    (uint)WantedEventType.Adventure => FinishAdventure(player, row.Id),
                    _ => player.Wanted.OnBattleEnded(true).Completed
                };
                Assert.True(completed, $"Entry {run.EntryId}, step {run.Step}, event {row.Id} did not complete");
            }

            foreach (var award in player.Wanted.CaptureRun()!.Current.Awards.Where(a => !a.Chosen).ToArray())
            {
                var replacement = player.Wanted.CaptureRun()!.Bionics.FirstOrDefault()?.UniqId ?? 0;
                Assert.Equal(expected: 0, player.Wanted.ChooseAward(player.Wanted.CurrentEntryId, award.AwardId, award.Uid, award.Options.First(), replacement).Result);
            }
            if (run.Step == run.MaxStep) return;
            var door = player.Wanted.Npcs().First(n => n.EventTo != 0);
            Assert.Equal(0, player.Wanted.InteractNpc(door.Id).Result);
            Assert.Equal(run.Step + 1, player.Wanted.CurrentStep);
        }
        Assert.Fail("Wanted route did not finish within 100 transitions");
    }

    private bool FinishAdventure(Player player, uint eventId)
    {
        var adventureId = Assets.Wanted.Event(eventId)!.StepStartAdd.Select(id => Assets.Wanted.Npc(id)!)
            .Single(n => n.NpcType == (uint)WantedNpcType.Adventure).Params;
        var contentId = Assets.Wanted.Adventure(adventureId)!.ContentHeadId;

        for (var guard = 0; guard < 50; guard++)
        {
            var content = Assets.Wanted.AdventureContent(contentId)!;
            var dialogId = content.DialogId.First();

            if (content.Type == Lunaria.Game.Resources.Tables.WantedAdventureContentType.Dialog)
            {
                while (Assets.Wanted.AdventureDialog(dialogId)!.NextId is > 0 and var nextDialog)
                    dialogId = nextDialog;
            }
            if (content.Type == WantedAdventureContentType.Choice && Assets.Wanted.AdventureBattlefield(dialogId) is > 0 and var field)
            {
                Assert.True(player.Wanted.MatchesBattle(field));
                player.Wanted.OnBattleEnded(true, new CSLeaveBattle { BattleFieldId = field });
            }
            var result = player.Wanted.OnAdventureResolved(adventureId, contentId, dialogId);
            var branch = player.Wanted.Adventures.Last(a => a.AdventureId == adventureId).OptionResult;
            Assert.True(Assets.Wanted.TryAdvanceAdventure(adventureId, contentId, dialogId, out var next, branch));
            Assert.Equal(0, result.Result);
            Assert.Equal(next == 0, result.Completed);
            if (next == 0) return result.Completed;

            Assert.Empty(result.StepDrop);
            contentId = next;
        }
        return false;
    }

    [Fact]
    public void Wanted_EventCompletionIncludesTheMostRecentFinishedStep()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        player.EnterWanted(10101);
        var eventId = player.Wanted.CurrentEventId;
        Assert.False(player.Wanted.IsEventComplete(eventId));
        Assert.True(player.Wanted.OnBattleEnded(true).Completed);

        foreach (var award in player.Wanted.CaptureRun()!.Current.Awards.ToArray())
        {
            Assert.Equal(expected: 0, player.Wanted.ChooseAward(player.Wanted.CurrentEntryId, award.AwardId, award.Uid, award.Options.First(), replacedBionicsUniqId: 0).Result);
        }
        var door = Assert.Single(player.Wanted.Npcs(), n => n.EventTo != 0);
        Assert.Equal(0, player.Wanted.InteractNpc(door.Id).Result);
        Assert.Equal(2u, player.Wanted.CurrentStep);
        Assert.True(player.Wanted.IsEventComplete(eventId));
    }

    [Fact]
    public void ServerLevelHouseAndInventoryTargets_RequireTheirWorldFacts()
    {
        var player = Fresh(fixture.LegacyScenarios);
        AtAction(player, actionId: 999870100);
        Assert.Empty(player.SettleServerTargets());
        player.Progress.Load(teamLevel: 30, teamExp: 0, satiety: 0, stamina: 0, DateTimeOffset.UtcNow);
        Assert.NotEmpty(player.SettleServerTargets());
        AtAction(player, actionId: 999890100);
        Assert.Empty(player.SettleServerTargets());
        player.Houses.MarkBought(100100201, DateTimeOffset.UtcNow);
        Assert.NotEmpty(player.SettleServerTargets());
        AtAction(player, actionId: 4100400700);
        Assert.Empty(player.SettleServerTargets());
        player.Bag.Add(itemId: 21800001, count: 1);
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Fact]
    public void ServerTaskTargets_StartNamedTask_AndWaitForCompletion()
    {
        var player = Fresh();
        AtAction(player, actionId: 7010005200);
        Assert.Equal(expected: 0, player.ReportTaskAction(taskType: 1, actionId: 7010005200, progress: 1).Code);
        Assert.True(player.Tasks.IsProcessing(type: 1, taskId: 70127));
        AtAction(player, actionId: 1100901000);
        Assert.Empty(player.SettleServerTargets());
        var state = player.Tasks.Processing.Values.Single();

        player.Tasks.Load([(state.Type, state.TaskId, state.CurrentStep.StepId, Array.Empty<(ulong, uint, uint)>().AsEnumerable())],
            [(1u, 11004u)]);
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Fact]
    public void ServerArrivalAndSavepointTargets_RequireALoadedMatchingMap()
    {
        var player = Fresh();
        AtAction(player, actionId: 4100800300);
        Assert.Empty(player.SettleServerTargets());
        player.Map.BeginEnter(mapId: 100001001001, teleportId: 0);
        Assert.Empty(player.SettleServerTargets());
        Assert.Equal(expected: 0, player.Map.FinishEnter());
        Assert.NotEmpty(player.SettleServerTargets());
        AtAction(player, actionId: 1100900600);
        Assert.Equal(0, player.ReportTaskAction(taskType: 1, actionId: 1100900600, progress: 1).Code);
        Assert.Equal(12020016ul, player.Map.Savepoint);
        Assert.True(TaskManager.MatchesMap("100.0", player.Map.MapId));
        Assert.False(TaskManager.MatchesMap("206", player.Map.MapId));
    }

    [Fact]
    public void ServerDungeonTarget_RejectsClientCompletionAndAcceptsAClear()
    {
        var player = Fresh();
        AtAction(player, actionId: 3110000700);
        Assert.Equal(expected: 0u, player.ReportTaskAction(taskType: 1, actionId: 3110000700, progress: 1).Outcome!.Progress.Progress);
        Assert.Equal(0, player.EnterDungeon(207004, 606001, 1).Code);
        Assert.NotEqual(0, player.FinishDungeon(207004, true, false, 0, replay: false).Code);
        Assert.Empty(player.SettleServerTargets());
        player.Dungeons.OnBattleEnded(240111351, victory: true);
        Assert.Equal(expected: 0, player.FinishDungeon(dungeonId: 207004, victory: true, leave: false, hordeKills: 0, replay: false).Code);
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Fact]
    public void ServerTargets_SaveRestoresEventProgressAndCommandReplayProtection()
    {
        var player = Fresh();
        AtAction(player, actionId: 1100100100);
        player.ReportTaskAction(taskType: 1, actionId: 1100100100, progress: 1);
        var applied = player.Tasks.AppliedEffects.ToArray();
        AtAction(player, actionId: 1100100100);
        player.Tasks.LoadAppliedEffects(applied);
        player.ReportTaskAction(taskType: 1, actionId: 1100100100, progress: 1);
        Assert.Equal(expected: 0u, player.Bag.CountOf(11041006));
        Assert.Single(player.Characters.All, c => c.CharacterId == 1006);
    }

    [Fact]
    public void Wanted_ConfigKeepsTrailingZeroes()
    {
        Assert.Equal(expected: 8000u, Assets.Wanted.ReviveMaxHp);
        Assert.Equal(expected: 4u, Assets.Wanted.CreatureMaxCount);
    }

    [Theory]
    [InlineData(1100203400UL, 1139u, 1u)]
    [InlineData(1102005400UL, 359u, 1u)]
    [InlineData(3111600500UL, 1439u, 61u)]
    [InlineData(1100900100UL, 1019u, 1u)]
    public void ServerTimeTargets_UseTimeOfDay(ulong actionId, uint start, uint elapsed)
    {
        var player = Fresh();
        AtAction(player, actionId);
        player.LoadGameTime(start);
        Assert.Equal(expected: 1u, player.Tasks.Maximum(type: 1, actionId));
        Assert.Empty(player.SettleServerTargets());
        player.AdvanceGameTime(elapsed);

        Assert.Contains(player.SettleServerTargets(),
            outcome => outcome.Progress.SettledActions.Any(a => a.ActionId == actionId && a.Progress == 1));
    }

    [Fact]
    public void ServerTimeTargets_DoNotCountElapsedMinutesAsClockTime()
    {
        var player = Fresh();
        AtAction(player, actionId: 1102005400);
        player.LoadGameTime(540);
        player.AdvanceGameTime(360);
        Assert.Empty(player.SettleServerTargets());
        player.AdvanceGameTime(900);
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Fact]
    public void ServerTargets_AllShippedTypesAreKnown_AndAlwaysSaved()
    {
        foreach (var (name, type) in new[] { ("QuestMain", 1u), ("POIQuest", 2u), ("Wanted", 3u), ("DailyTask", 4u) })
        foreach (var row in fixture.Rows("P_TaskActions_" + name))
        {
            if (!row.TryGetProperty("serverTargetType", out var target) || target.GetInt32() == 0) continue;

            Assert.True(Enum.IsDefined((ServerTarget)target.GetInt32()));
            Assert.True(Assets.Tasks.IsServerSaved(type, row.GetProperty("id").GetUInt64()));
        }
    }

    [Fact]
    public void ServerGiveItems_WaitsForClientSignal_AndCannotReplay()
    {
        var player = Fresh();
        AtAction(player, actionId: 1100100100);
        Assert.Empty(player.SettleServerTargets());
        Assert.Equal(expected: 0u, player.Bag.CountOf(11041006));
        Assert.Equal(expected: 0, player.ReportTaskAction(taskType: 1, actionId: 1100100100, progress: 1).Code);
        Assert.NotNull(player.Characters.InstanceOf(1006));
        player.ReportTaskAction(taskType: 1, actionId: 1100100100, uint.MaxValue);
        Assert.Equal(expected: 0u, player.Bag.CountOf(11041006));
    }

    [Fact]
    public void ServerTakeItems_IsAtomic_AndRetriesWhenInventoryArrives()
    {
        var player = Fresh();
        AtAction(player, actionId: 310152000);
        player.Bag.Add(itemId: 21400001, count: 1);
        player.ReportTaskAction(taskType: 1, actionId: 310152000, progress: 1);
        Assert.Equal(expected: 1u, player.Bag.CountOf(21400001));

        foreach (var id in new uint[] { 21400002, 21400003, 21400004 })
        {
            player.Bag.Add(id, count: 1);
        }
        Assert.NotEmpty(player.SettleServerTargets());

        foreach (var id in new uint[] { 21400001, 21400002, 21400003, 21400004 })
        {
            Assert.Equal(expected: 0u, player.Bag.CountOf(id));
        }
    }

    [Fact]
    public void ServerCaseTargets_OnlyGrantNamedClues_AndRequireOwnership()
    {
        var player = Fresh(fixture.LegacyScenarios);
        AtAction(player, actionId: 110037002);
        player.ReportTaskAction(taskType: 1, actionId: 110037002, progress: 1);
        Assert.Empty(player.Cases.ToCaseData().ProcessingCase.Single(c => c.CaseId == 1002).ClueStatus);
        Assert.NotEqual(expected: 0, player.Cases.PutClues([new() { ClueId = 1002201 }], player.UtcNow).Result);
        AtAction(player, actionId: 110037003);
        Assert.Equal(expected: 0, player.ReportTaskAction(taskType: 1, actionId: 110037003, progress: 1).Code);

        Assert.Equal(expected: 1002201UL,
            Assert.Single(player.Cases.ToCaseData().ProcessingCase.Single(c => c.CaseId == 1002).ClueStatus).ClueId);
        Assert.Equal(expected: 0, player.Cases.PutClues([new() { ClueId = 1002201 }], player.UtcNow).Result);
        AtAction(player, actionId: 8030101000);
        Assert.Empty(player.SettleServerTargets());

        foreach (var clue in new ulong[] { 1002202, 1002203 })
        {
            Assert.True(player.Cases.GiveClue(clue, player.UtcNow));
            Assert.Equal(expected: 0, player.Cases.PutClues([new() { ClueId = clue }], player.UtcNow).Result);
        }
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Fact]
    public void ServerEventTargets_IgnoreClientProgress_AndCountOnlyMatchingEvents()
    {
        var player = Fresh();
        AtAction(player, actionId: 1100206101);
        var report = player.ReportTaskAction(taskType: 1, actionId: 1100206101, uint.MaxValue);
        Assert.Equal(expected: 0u, report.Outcome!.Progress.Progress);
        player.RecordTaskEvent(ServerTarget.BuyItem, id: 21206002);
        Assert.Empty(player.SettleServerTargets());
        player.RecordTaskEvent(ServerTarget.BuyItem, id: 11041004);
        Assert.NotEmpty(player.SettleServerTargets());
        AtAction(player, actionId: 4100600100);
        player.RecordTaskEvent(ServerTarget.CompleteBattle, id: 123);
        Assert.NotEmpty(player.SettleServerTargets());
    }

    [Theory]
    [InlineData(1001u), InlineData(1003u), InlineData(1004u), InlineData(1006u)]
    [InlineData(1007u), InlineData(1501u), InlineData(1502u), InlineData(1505u)]
    public void PlayableCharacters_HaveTheirFiveSkillGroups(uint characterId)
    {
        // The bundled 1505 row once listed 15056 as a sixth group, which left the character without skills.
        Assert.Equal(5, Assets.Characters.StartingSkillGroups(characterId).Count);
    }

    [Fact]
    public void PurchaseStep_CountsTheShopPurchase_NotEatingTheItem()
    {
        // Step 31001028 "Purchase Joyous Soda Bread": the bread is handed to Alf at the next step.
        var player = Fresh();
        AtAction(player, actionId: 3100102800);
        var now = DateTimeOffset.UtcNow;
        player.Wallet.Credit(1, 10_000);
        player.Bag.Add(21206013, 1);
        player.UseItem(21206013, 1, []);
        Assert.Empty(player.SettleServerTargets());

        Assert.Equal(0, player.BuyFromShop(103, [(10300001, 1)], now).Code);
        Assert.NotEmpty(player.SettleServerTargets());
        Assert.True(player.Bag.CountOf(21206013) >= 1);
    }

    [Fact]
    public void BattlePass_CanLeaveFirstLevel_AndRetainsRemainder()
    {
        var player = Fresh();
        using var operation = player.BeginOperation(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        var result = player.BattlePasses.AddExp(passId: 1001, exp: 250);
        Assert.Equal(expected: 2u, result.Data.Level);
        Assert.Equal(expected: 50u, result.Data.Exp);
        var saved = player.BattlePasses.Passes[1001];
        player.BattlePasses.Load([(1001, saved.Level, saved.Exp, saved.AwardLevel)]);
        Assert.Equal(expected: 50u, player.BattlePasses.Passes[1001].Exp);
        Assert.Equal(Assets.BattlePasses.MaxLevel(1001), player.BattlePasses.AddExp(passId: 1001, uint.MaxValue).Data.Level);
    }

    [Fact]
    public void GameplayState_RoundTripsWithoutDatabaseAccess()
    {
        var player = Fresh();
        player.LoadGameTime(540);
        player.ClearSaveDirty();
        player.AdvanceGameTime(1140);
        Assert.Equal(240u, player.GameTimeMinutes);
        Assert.True(player.SaveDirty);
        player.Cases.OpenCase(1002, player.UtcNow);
        player.Cases.GiveClue(1002201, player.UtcNow);
        var placed = fixture.Placements[0];
        player.Collections.ApplyCollected(placed.Id, DateTimeOffset.UtcNow);
        var node = player.Collections.Entries.Single();
        var now = player.UtcNow;
        player.SignIn.Attend(id => id == 1001, now);
        player.Houses.MarkBought(100100201, now.AddHours(-2));
        player.Houses.MarkUpgraded(100100201, now);

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = Fresh();
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)!);
        Assert.Equal(expected: 240u, restored.GameTimeMinutes);
        Assert.Contains(expected: 1002201UL, restored.Cases.States[1002].Clues.Keys);
        Assert.Contains(node.Value.Cfg, restored.Collections.Gathered);
        Assert.Equal(player.SignIn.LastAttendanceDay, restored.SignIn.LastAttendanceDay);
        Assert.Equal(120 * Assets.Houses.IncomePerMinute(100100201, 1), restored.Houses.AccruedIncome(100100201, now));
    }

    [Fact]
    public void AchievementRewards_DeduplicateIdsAndRejectReplay()
    {
        var player = Fresh();
        var achievement = Assets.Achievements.All.First();
        player.Achievements.Reconcile((_, _) => ulong.MaxValue, player.UtcNow);
        var claim = player.Achievements.PrepareClaim([achievement.Id], []);
        Assert.Equal(0, claim.Response.Result);
        var duplicate = player.Achievements.PrepareClaim([achievement.Id, achievement.Id], []);
        Assert.Equal(claim.Response, duplicate.Response);
        Assert.Equal(claim.Rewards, duplicate.Rewards);
        Assert.NotEmpty(claim.Rewards);
        player.Achievements.MarkClaimed(claim.Response);
        Assert.NotEqual(0, player.Achievements.PrepareClaim([achievement.Id], []).Response.Result);
    }

    [Fact]
    public void MonthCard_RenewalDoesNotPayTheUnsubscribedGap()
    {
        var player = Fresh();
        var now = DateTimeOffset.FromUnixTimeSeconds(1700000000);
        player.MonthCards.Load([(2001u, now.AddDays(-10).ToUnixTimeSeconds(), now.AddDays(-20).ToUnixTimeSeconds())]);
        Assert.True(player.MonthCards.Cards[2001].OverdueAt < now);
        player.MonthCards.Buy(cardId: 2001, now);
        Assert.Empty(player.MonthCards.DueDailyGrants(now));
        Assert.Equal(expected: 90u, Assert.Single(Assert.Single(player.MonthCards.DueDailyGrants(now.AddDays(1))).Grant).Count);
        Assert.True(player.MonthCards.Cards[2001].OverdueAt < now.AddDays(31));
    }

    [Fact]
    public void Wanted_RejectsInvalidEventsRestoresConfiguredStepCount_AndRejectsRevivingLivingCharacters()
    {
        var player = Fresh();
        Assert.NotEqual(expected: 0, player.WantedStaminaExchange(10101, 1).Result);
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(expected: 0, player.EnterWanted(10101));
        var run = player.Wanted.CaptureRun()!;
        Assert.Throws<InvalidDataException>(() => player.Wanted.Load([], run with { Current = run.Current with { EventId = 0 } }));
        player.Wanted.Load([], run with { MaxStep = uint.MaxValue });
        Assert.NotEqual(expected: 0u, player.Wanted.CurrentEventId);
        Assert.Equal(Assets.Wanted.MaxStep(run.RouteId), player.Wanted.CaptureRun()!.MaxStep);
        player.Wanted.CreditCoins(1000);
        Assert.NotEqual(expected: 0, player.BuyWantedRevive(player.CurrentTeamMembers()));
        Assert.Equal(1000u, player.Wanted.CoinsCurrent);
    }

    [Fact]
    public void Wanted_EnteringShopCompletesTheEventAndOffersTheNextRoom()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        player.EnterWanted(10101);
        var first = Assets.Wanted.Event(player.Wanted.CurrentEventId)!;
        player.SettleServerTargets().ToArray();
        Assert.Equal(first.Id, player.Wanted.CurrentEventId);
        Assert.False(player.Wanted.OnAdventureResolved(adventureId: 0, contentId: 0, dialogId: 0).Completed);
        WantedScenario.AtRoom(Assets, player.Wanted, 3, 13);
        Assert.True(player.Wanted.OnBattleEnded(true).Completed);
        foreach (var award in player.Wanted.CaptureRun()!.Current.Awards)
            Assert.Equal(0, player.Wanted.ChooseAward(10101, award.AwardId, award.Uid, award.Options.First(), 0).Result);
        var door = Assert.Single(player.Wanted.Npcs(), n => n.EventTo == 15);
        var result = player.InteractWantedNpc(door.Id);
        Assert.Equal(0, result.Result);
        Assert.NotNull(result.Step);
        Assert.True(player.Wanted.IsEventComplete(15));
        Assert.Contains(player.Wanted.Npcs(), n => n.EventTo == 16);
    }

    [Fact]
    public void Starter_OpensTheStoryOnItsFirstQuestMap()
    {
        Assert.Equal(900001001001ul, Assets.Starter.MapId);
        Assert.Equal(900001001001ul, Assets.Starter.FallbackMap);
        Assert.False(Assets.Maps.IsPlayable(Assets.Starter.MapId));
        Assert.False(Assets.Maps.IsPlayable(Assets.Starter.FallbackMap));
    }
}
