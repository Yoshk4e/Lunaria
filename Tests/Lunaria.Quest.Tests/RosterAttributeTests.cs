using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client creates a character without attributes with 0 HP, and never gives control of a team of them.</summary>
[Collection("quest-gameplay")]
public sealed class RosterAttributeTests(QuestGameplayFixture fixture)
{
    private const uint Newcomer = 1501;

    private Player WithNewcomer(out ulong id, out IReadOnlyList<object> changes)
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.DrainGameplayChanges();
        player.GrantRewards([new ItemGrant(fixture.Data.Items.CharacterCardFor(Newcomer)!.Value, 1)], EnmItemReason.EnmItemChangeNormal);
        changes = player.DrainGameplayChanges().ToArray<object>();
        id = player.Characters.InstanceOf(Newcomer)!.InstId;
        return player;
    }

    private static bool Alive(PBCharacterAttribData data) =>
        data.AttribData.Any(value => value.AttribType == 1001 && value.TotalBase + value.TotalAdd > 0);

    [Fact]
    public async Task EmptyQueryReturnsTheCharactersOutsideTheTeam()
    {
        var player = WithNewcomer(out var id, out _);
        Assert.DoesNotContain(id, player.CurrentTeamMembers());

        var reply = await new HandleOutsideAttribQuery(NullLogger<HandleOutsideAttribQuery>.Instance)
            .OnPacket(new NetContext(player, null!, null!, null!, fixture.Data, null!), new CSOutsideAttribQuery());

        Assert.Equal(player.Characters.All.Select(character => character.InstId).Order(), reply.Data.Select(data => data.InstId).Order());
        Assert.All(reply.Data, data => Assert.True(Alive(data)));
    }

    [Fact]
    public void NewCharacterArrivesWithItsAttributes()
    {
        WithNewcomer(out var id, out var changes);

        var attributes = Assert.Single(changes.OfType<SCOutsideAttribNtf>(), change => change.Data.InstId == id);
        Assert.True(Alive(attributes.Data));
        var order = changes.ToList();
        Assert.True(order.FindIndex(change => change is SCCharacterNewcomerNtf) < order.IndexOf(attributes));
    }
}
