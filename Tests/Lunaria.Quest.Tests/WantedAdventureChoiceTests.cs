using System.Text.Json;
using System.Threading.Channels;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Wanted;
using Lunaria.GameServer;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedAdventureChoiceTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10102;
    private const uint Room = 1208;
    private const uint Adventure = 108;
    private const uint Choice = 1082;

    [Theory]
    [InlineData(0, WantedAdventureOptionResult.Failure)]
    [InlineData(99, WantedAdventureOptionResult.Success)]
    public async Task ChoiceReplyAndSavedBranchMatch(int roll, WantedAdventureOptionResult expected)
    {
        var player = EnterAdventure(roll);
        Assert.Equal(0, player.ResolveWantedAdventure(Adventure, 10801, 1080104).Result);
        var request = new CSWantedAdventureChangeReq { AdventureId = Adventure, ContentId = 10802, DialogId = Choice };

        var reply = await SendChoice(player, request);

        Assert.Equal(0, reply.Result);
        Assert.Equal((int)expected, reply.Adventure.OptionResult);
        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = NewPlayer(99 - roll);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));
        Assert.Equal(reply, await SendChoice(restored, request));

        const uint successContent = 10804;
        const uint successDialog = 1080109;
        const uint failureContent = 10805;
        const uint failureDialog = 1080111;
        var failed = expected == WantedAdventureOptionResult.Failure;
        var wrong = restored.ResolveWantedAdventure(Adventure, failed ? successContent : failureContent, failed ? successDialog : failureDialog);
        Assert.NotEqual(0, wrong.Result);
        var completed = restored.ResolveWantedAdventure(Adventure, failed ? failureContent : successContent, failed ? failureDialog : successDialog);
        Assert.Equal(0, completed.Result);
        Assert.True(completed.Completed);
    }

    private async Task<SCWantedAdventureChangeRes> SendChoice(Player player, CSWantedAdventureChangeReq request)
    {
        var outbound = Channel.CreateUnbounded<byte[]>();
        var aes = new AesSession(new byte[16]);
        using var metrics = new GameServerMetrics(
            new ConnectionGate(new GameServerOptions(), NullLogger<ConnectionGate>.Instance),
            new SessionClock(NullLogger<SessionClock>.Instance));
        var context = new NetContext(player, null!, new SessionCodec(aes), outbound.Writer, fixture.Data, metrics);
        var handler = new HandleWantedAdventureChangeReq();
        await context.RunCommittedAsync(() => handler.OnPacket(context, request), _ => Task.CompletedTask);

        var replies = new List<SCWantedAdventureChangeRes>();
        while (outbound.Reader.TryRead(out var bytes))
        {
            using var reader = new FrameReader(new MemoryStream(bytes));
            var incoming = Assert.IsType<Incoming.Data>(Incoming.Decode((await reader.NextFrameAsync())!));
            var message = CSMsgPkg.Parser.ParseFrom(incoming.Decrypt(aes));
            if (message.Head.Cmd == (uint)EClientServerCmds.ScWantedAdventureChangeRes)
                replies.Add(SCWantedAdventureChangeRes.Parser.ParseFrom(message.Body));
        }

        return Assert.Single(replies);
    }

    [Theory]
    [InlineData(1202u, 102u, 1021u, EWantedAwardType.AddRelicSelect)]
    [InlineData(1218u, 118u, 1182u, EWantedAwardType.AddBlessSelect)]
    public void DialogueRewardOffersOneSavedChoice(uint room, uint adventure, uint option, EWantedAwardType awardType)
    {
        var player = EnterAdventure(99, room);
        var assets = fixture.Data.Wanted;
        var intro = assets.AdventureContent(assets.Adventure(adventure)!.ContentHeadId)!;
        Assert.Equal(0, FinishDialog(player, intro).Result);
        var accepted = player.ResolveWantedAdventure(adventure, intro.NextDialogId.Single(), option);
        Assert.Equal(0, accepted.Result);
        Assert.False(accepted.Completed);
        Assert.Empty(player.Wanted.CaptureRun()!.Current.Awards);
        Assert.NotEqual(0, player.ResolveWantedAdventure(adventure, intro.NextDialogId.Single(), option).Result);

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = NewPlayer(99);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));
        var ending = assets.AdventureContent(assets.AdventureOption(option)!.SuccessNextContentId)!;
        var completed = FinishDialog(restored, ending);

        Assert.Equal(0, completed.Result);
        Assert.True(completed.Completed);
        var offer = Assert.Single(completed.Step!.StepData.AwardList);
        Assert.Equal((uint)awardType, offer.Type);
        var selected = (uint)offer.AwardId[0];
        Assert.Equal(0, restored.ChooseWantedAward(Entry, offer.Id, offer.Uid, selected, 0).Result);
        Assert.NotEqual(0, restored.ChooseWantedAward(Entry, offer.Id, offer.Uid, selected, 0).Result);
        var resources = restored.Wanted.ToResource();
        Assert.Equal(selected, Assert.Single(awardType == EWantedAwardType.AddRelicSelect ? resources.RelicsIds : resources.BlessIds));
    }

    private WantedAdventureOutcome FinishDialog(Player player, PWPAdvContentTable content)
    {
        var dialog = fixture.Data.Wanted.AdventureDialog(content.DialogId.First())!;
        while (dialog.NextId != 0) dialog = fixture.Data.Wanted.AdventureDialog(dialog.NextId)!;

        return player.ResolveWantedAdventure(content.AdventureId, content.Id, dialog.Id);
    }

    private Player NewPlayer(int roll) => new(1, fixture.Data, random: new GameplayRandom(wanted: new ChoiceRandom(roll)));

    private Player EnterAdventure(int roll, uint room = Room)
    {
        var player = NewPlayer(roll);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).ToArray());
        var run = player.Wanted.CaptureRun()!;
        const uint adventureStep = 3;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, adventureStep).Single();
        player.Wanted.Load([], run with {
            Step = adventureStep,
            Current = new WantedStepSnapshot(EnmWantedStepStatus.EnmWssStart, process.Id, room, false, [])
        });
        return player;
    }

    private sealed class ChoiceRandom(int roll) : Random
    {
        public override int Next(int maxValue) => maxValue == 100 ? roll : 0;
        public override long NextInt64(long maxValue) => 0;
    }
}
