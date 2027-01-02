using System.Threading.Channels;
using Lunaria.Game.Mail;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.Proto;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Msg;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class RoleSessionTests
{
    [Theory]
    [InlineData(EnmTmpTeamType.Dungeon, 1u)]
    [InlineData(EnmTmpTeamType.Wanted, 10101u)]
    public async Task TemporaryGems_SurviveSelectionActivationAndRoleReload(EnmTmpTeamType type, uint source)
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var player = ctx.Player;
        player.Tasks.Load([], [(TaskAssets.QuestMain, 31100u)]);
        player.ReconcileTemporaryTeam();
        player.Progress.Load(20, 0, 0, 240, player.UtcNow);
        player.Bag.Add(21501018, 1);
        player.Bag.Add(21501019, 1);
        var permanent = player.Teams.CurTeamData(player.Characters);
        var proposed = player.QueryTemporaryTeam((int)type, source)!;
        proposed.MemberData[0].GemSlots.Add(new GemSlotData { GemSlotId = 1, GemItemid = 21501018, GemState = EnmGemStatus.Invalid });
        proposed.MemberData[0].GemSlots.Add(new GemSlotData { GemSlotId = 3, GemItemid = 21501019, GemState = EnmGemStatus.Invalid });
        var result = player.UpdateTemporaryTeam((int)type, source, proposed);
        Assert.Equal(0, result.Result);
        var expected = result.Team!.MemberData[0].GemSlots.Clone();
        if (type == EnmTmpTeamType.Wanted)
            Assert.Empty(expected); // Catalysts come from the run, never the permanent bag.
        else
        {
            Assert.Equal(new[] { (1u, 21501018u), (3u, 21501019u) }, expected.Select(g => (g.GemSlotId, g.GemItemid)));
            Assert.All(expected, g => Assert.Equal(EnmGemStatus.Valid, g.GemState));
        }
        Assert.Equal(permanent, player.Teams.CurTeamData(player.Characters));

        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        player = ctx.Player;
        Assert.Equal(expected, player.QueryTemporaryTeam((int)type, source)!.MemberData[0].GemSlots);
        switch (type)
        {
            case EnmTmpTeamType.Wanted:
                // The entry packet carries only character IDs, so keep the saved gems.
                player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
                Assert.Equal(0, player.EnterWanted(source, proposed.MemberData.Select(m => m.CharacterId).ToArray()));
                break;
            case EnmTmpTeamType.Dungeon:
                Assert.Equal(0, player.EnterDungeon(50000101, 0, 1).Code);
                break;
        }
        Assert.Equal(expected, player.CurrentTeamData()!.TeamData.MemberData[0].GemSlots);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Equal(expected, ctx.Player.QueryTemporaryTeam((int)type, source)!.MemberData[0].GemSlots);
        Assert.Equal(permanent, ctx.Player.Teams.CurTeamData(ctx.Player.Characters));
    }

    [Fact]
    public async Task FixedStoryTeam_RejectsGemEditsAndRetainsConfiguredLoadoutOnReload()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var player = ctx.Player;
        const int type = (int)EnmTmpTeamType.World;
        var extension = _assets.TmpTeams.GetBySrc(5)!.TaskType;
        var original = player.QueryTemporaryTeam(type, 5, extension)!;
        var proposed = original.Clone();
        player.Bag.Add(21501018, 1);
        proposed.MemberData[0].GemSlots.Add(new GemSlotData { GemSlotId = 1, GemItemid = 21501018 });
        Assert.NotEqual(0, player.UpdateTemporaryTeam(type, 5, proposed, extension).Result);
        EnterStoryTeam(player);
        Assert.Equal(original.MemberData, player.CurrentTeamData()!.TeamData.MemberData);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Equal(original.MemberData, ctx.Player.QueryTemporaryTeam(type, 5, extension)!.MemberData);
    }

    [Theory]
    [InlineData(EnmTmpTeamType.Dungeon, 1u)]
    [InlineData(EnmTmpTeamType.Wanted, 10101u)]
    [InlineData(EnmTmpTeamType.World, 5u)]
    public async Task TemporaryGems_RejectInvalidSelectionsWithoutMutation(EnmTmpTeamType type, uint source)
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var player = ctx.Player;
        player.Tasks.Load([], []);
        player.ReconcileTemporaryTeam();
        foreach (var id in new uint[] { 21501018, 21501019, 21501020 }) player.Bag.Add(id, 1);
        var extension = type == EnmTmpTeamType.World ? _assets.TmpTeams.GetBySrc(source)!.TaskType : 0u;
        var original = player.QueryTemporaryTeam((int)type, source, extension)!;
        foreach (var fault in new[] { "unknown", "unowned", "slot", "duplicate", "budget" })
        {
            var proposed = original.Clone();
            var slots = proposed.MemberData[0].GemSlots;
            slots.Add(new GemSlotData { GemSlotId = fault == "slot" ? 4u : 1u,
                GemItemid = fault == "unknown" ? uint.MaxValue : fault == "unowned" ? 21501021u : 21501018u });
            if (fault == "duplicate") slots.Add(slots[0].Clone());
            if (fault == "budget")
            {
                slots.Add(new GemSlotData { GemSlotId = 2, GemItemid = 21501019 });
                slots.Add(new GemSlotData { GemSlotId = 3, GemItemid = 21501020 });
            }
            Assert.NotEqual(0, player.UpdateTemporaryTeam((int)type, source, proposed, extension).Result);
            Assert.Equal(original, player.QueryTemporaryTeam((int)type, source, extension));
        }
    }

    [Fact]
    public async Task AdventureReplies_DistinguishRejectionProgressAndCompletion()
    {
        var ctx = Context();
        var request = new CSWantedAdventureChangeReq { AdventureId = 100, ContentId = 10001, DialogId = 0 };
        Assert.NotEqual(0, ctx.Player.ResolveWantedAdventure(request.AdventureId, request.ContentId, request.DialogId).Result);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.NotEqual(0, ctx.Player.ResolveWantedAdventure(request.AdventureId, request.ContentId, request.DialogId).Result);
        ctx.Player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, ctx.Player.EnterWanted(10101));
        Assert.NotEqual(0, ctx.Player.ResolveWantedAdventure(request.AdventureId, request.ContentId, request.DialogId).Result);
        WantedScenario.AtRoom(_assets, ctx.Player.Wanted, 7, 18);
        Assert.Equal(18u, ctx.Player.Wanted.CurrentEventId);
        var contentId = _assets.Wanted.Adventure(100)!.ContentHeadId;
        var progressed = false;
        var completed = false;
        for (var guard = 0; guard < 50; guard++)
        {
            var content = _assets.Wanted.AdventureContent(contentId)!;
            var dialogId = content.DialogId.First();
            if (content.Type == Lunaria.Game.Resources.Tables.WantedAdventureContentType.Dialog)
                while (_assets.Wanted.AdventureDialog(dialogId)!.NextId is > 0 and var nextDialog) dialogId = nextDialog;
            Assert.True(_assets.Wanted.TryAdvanceAdventure(100, contentId, dialogId, out var next));
            var before = ctx.Player.Wanted.Adventures.ToArray();
            Assert.NotEqual(0, ctx.Player.ResolveWantedAdventure(100, uint.MaxValue, dialogId).Result);
            Assert.Equal(before, ctx.Player.Wanted.Adventures);
            var valid = new CSWantedAdventureChangeReq { AdventureId = 100, ContentId = contentId, DialogId = dialogId };
            var reply = ctx.Player.ResolveWantedAdventure(valid.AdventureId, valid.ContentId, valid.DialogId);
            Assert.Equal(0, reply.Result);
            Assert.Equal(next == 0, reply.Completed);
            Assert.NotEqual(0, (ctx.Player.ResolveWantedAdventure(valid.AdventureId, valid.ContentId, valid.DialogId)).Result);
            if (next == 0) { completed = true; break; }
            progressed = true;
            contentId = next;
        }
        Assert.True(progressed);
        Assert.True(completed);
    }

    [Fact]
    public async Task DungeonRewards_IncludeInventoryMarkersAndRewardQuantities()
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var ctx = Context(outbound, _fixture.LegacyScenarios);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        ctx.Player.Progress.Load(1, 0, 0, 240, ctx.Player.UtcNow);
        Assert.Equal(0, ctx.Player.EnterDungeon(203001, 0, 1).Code);
        ctx.Player.Dungeons.OnBattleEnded(203002001, victory: true);
        ReadReplyPackets(outbound);
        await new HandleDungeonsFinish().OnPacket(ctx, new() { DungeonsId = 203001, Victory = true });
        var reply = DungeonFinishReply(ReadReplyPackets(outbound));
        Assert.Equal(0, reply.Result);
        Assert.NotEmpty(reply.RewardList);
        var stored = reply.RewardList.Where(g => ctx.Player.Bag.CountOf(g.ItemId) > 0).ToArray();
        Assert.NotEmpty(stored);
        Assert.All(stored, item => {
            Assert.True(item.IsNew);
            Assert.True(ctx.Player.Bag.CountOf(item.ItemId) >= item.ItemNum);
            Assert.True(item.ItemNum > 0);
        });
        ctx.Player.Bag.ClearNewFlags(stored.Select(g => g.ItemId));
        Assert.All(ctx.Player.RewardItems(stored.Select(g => new ItemGrant(g.ItemId, 1))), item => {
            Assert.False(item.IsNew);
            Assert.Equal(1u, item.ItemNum);
        });
    }

    [Fact]
    public async Task HordeFinish_SendsTheBestScoreAndClaimedStars()
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var ctx = Context(outbound);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        ctx.Player.Progress.Load(1, 0, 0, 240, ctx.Player.UtcNow);
        Assert.Equal(0, ctx.Player.EnterDungeon(11120201, 0, 1).Code);
        ctx.Player.Dungeons.OnBattleEnded(11120201, victory: true);
        ReadReplyPackets(outbound);

        await new HandleDungeonsFinish().OnPacket(ctx,
            new() { DungeonsId = 11120201, Victory = true, HordeData = new HordeFinishDataReq { KillCount = 40 } });

        var packets = ReadReplyPackets(outbound);
        Assert.Equal(0, DungeonFinishReply(packets).Result);
        var command = MessageCmdRegistry.CmdIdOf(new SCHordeDataNtf());
        var ntf = SCHordeDataNtf.Parser.ParseFrom(Assert.Single(packets, p => p.Head.Cmd == command).Body);
        Assert.Equal(11120201u, ntf.Id);
        Assert.Equal(40u, ntf.KillCount);
        Assert.Equal(2u, ntf.StarAward);
    }

    [Fact]
    public async Task HordeSettlement_ShowsTheKillsOfThisRun()
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var ctx = Context(outbound);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        ctx.Player.Progress.Load(1, 0, 0, 240, ctx.Player.UtcNow);
        foreach (var (kills, shown) in new[] { (40u, 40u), (12u, 12u) })
        {
            Assert.Equal(0, ctx.Player.EnterDungeon(11120201, 0, 1).Code);
            ctx.Player.Dungeons.OnBattleEnded(11120201, victory: true);
            ReadReplyPackets(outbound);
            await new HandleDungeonsFinish().OnPacket(ctx,
                new() { DungeonsId = 11120201, Victory = true, HordeData = new HordeFinishDataReq { KillCount = kills } });
            var reply = DungeonFinishReply(ReadReplyPackets(outbound));
            Assert.Equal(0, reply.Result);
            Assert.Equal(shown, reply.HordeData.KillCount);
        }
        Assert.Equal(40u, ctx.Player.Dungeons.Hordes[11120201].KillCount);
    }

    private static SCDungeonsFinish DungeonFinishReply(IEnumerable<CSMsgPkg> packets) => SCDungeonsFinish.Parser.ParseFrom(
        Assert.Single(packets, packet => packet.Head.Cmd == (uint)EClientServerCmds.ScDungeonsFinish).Body);

    [Fact]
    public async Task MailText_AndTemplateParametersSurviveDatabaseReloadAndWireEncoding()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var player = ctx.Player;
        var now = player.UtcNow.ToUnixTimeSeconds();
        var texts = new[] { new MailText("en_US", "Rewards", "Lunaria", "Your rewards are attached."),
            new MailText("ja_JP", "報酬", "Lunaria", "アイテムを受け取ってください。") };
        var system = player.Mails.SendSystem(player.Guid, [new ItemGrant(21206001, 2)], true, now, texts).Added!;
        var template = player.Mails.SendFromTemplate(player.Guid, 1, now, ["Detective", "42"]).Added!;
        Assert.NotNull(system);
        Assert.NotNull(template);
        Assert.Null(player.Mails.SendSystem(player.Guid, [], false, now, []).Added);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var wire = ctx.Player.Mails.ToMailData(ctx.Player.Mails.Get(system.MailId)!);
        Assert.Equal(texts.Select(t => t.Content), wire.Contents.Select(t => t.Content.ToStringUtf8()));
        Assert.Equal(texts.Select(t => t.Language), wire.Contents.Select(t => t.Language.ToStringUtf8()));
        Assert.Equal(texts.Select(t => t.Title), wire.Contents.Select(t => t.Title.ToStringUtf8()));
        Assert.Equal(new[] { "Detective", "42" }, ctx.Player.Mails.ToMailData(ctx.Player.Mails.Get(template.MailId)!)
            .TemplateContentParams.Select(p => p.Param.ToStringUtf8()));
    }

    [Fact]
    public async Task MailTextMigration_PreservesExistingAttachments()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new GameDbContext(new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20260907000000_AddRoleMotives");
        // Seed the original schema before later migrations add login and revision columns.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO accounts (id, account_key, userid, channel_name, channel_uid, udid, created_at, last_login_at)
            VALUES (1, 'mail-upgrade', 'mail-upgrade', '', '', '', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP);
            INSERT INTO roles (id, account_id, slot, name, second_name, gender, initialized, last_minted_inst_id, created_at, updated_at)
            VALUES (1, 1, 0, '', '', 0, 0, 0, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP);
            """);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO role_mails (role_id, mail_id, template_id, type, important, open, has_attach, items, time, expire_time)
            VALUES (1, 7, 1, 2, 0, 0, 1, {0}, 1, 0)
            """, new object[] { "[{\"ItemId\":21206001,\"Count\":2}]" });
        await db.Database.MigrateAsync();
        var mail = await db.RoleMails.SingleAsync();
        Assert.Equal(7, mail.MailId);
        Assert.Equal("[{\"ItemId\":21206001,\"Count\":2}]", mail.Items);
        Assert.Equal("[]", mail.Contents);
        Assert.Equal("[]", mail.TemplateContentParams);
    }

    [Fact]
    public async Task WantedSettlement_ReportsExistingPassScoreWhenNoExperienceIsAdded()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        ctx.Player.BattlePasses.Load([(1001u, 1u, 25u, 0u)]);
        ctx.Player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, ctx.Player.EnterWanted(10101));
        var run = ctx.Player.Wanted.CaptureRun()!;
        ctx.Player.Wanted.Load([], run with { Rewards = new WantedRunRewards(PassId: 1001) });
        var result = ctx.Player.WantedOver();
        Assert.Equal(0, result.Result);
        Assert.False(result.Settlement!.Victory);
        Assert.Equal(0u, result.Settlement.BattlePassAddScore);
        Assert.Equal(125u, result.Settlement.BattlePassTotalScore);
    }
}
