using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedSwitchTests(QuestGameplayFixture fixture)
{
    private const uint GemDescriptions = 1;
    private const uint BlessDescriptions = 2;
    private const uint RelicDescriptions = 3;

    [Fact]
    public void ExistingSavesReceiveNativeDefaults()
    {
        var player = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(player, RoleSaveMigrations.Read($$"""
            { "schema_version": {{RoleSaveMigrations.CurrentVersion}}, "wanted_progress": {} }
            """));

        var switches = player.Wanted.ToOutsideData(0).Switches;

        Assert.Equal(new[] { GemDescriptions, BlessDescriptions, RelicDescriptions }, switches.Select(row => row.Id));
        Assert.All(switches, row => Assert.Equal((uint)WantedSwitchValue.Disabled, row.Value));
        Assert.Equal(switches, player.Wanted.QuerySwitches().Switches);
    }

    [Fact]
    public void AChangedSwitchSurvivesReload()
    {
        var player = new Player(1, fixture.Data);
        var update = player.Wanted.SetSwitch(GemDescriptions, WantedSwitchValue.Enabled);
        Assert.Equal(0, update.Result);
        Assert.Equal(GemDescriptions, update.Id);
        Assert.Equal((uint)WantedSwitchValue.Enabled, update.Value);
        Assert.True(player.Changes.IsChanged("Wanted"));

        var save = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(save));

        var switches = restored.Wanted.ToOutsideData(0).Switches;
        Assert.Equal((uint)WantedSwitchValue.Enabled, switches.Single(row => row.Id == GemDescriptions).Value);
        Assert.All(switches.Where(row => row.Id != GemDescriptions), row => Assert.Equal((uint)WantedSwitchValue.Disabled, row.Value));
        Assert.Equal(switches, restored.Wanted.QuerySwitches().Switches);
    }

    [Fact]
    public void ARejectedUpdateReturnsTheCurrentValue()
    {
        var player = new Player(1, fixture.Data);
        player.Wanted.SetSwitch(GemDescriptions, WantedSwitchValue.Enabled);

        var unknown = player.Wanted.SetSwitch(0, WantedSwitchValue.Enabled);
        var invalid = player.Wanted.SetSwitch(GemDescriptions, (WantedSwitchValue)uint.MaxValue);

        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, unknown.Result);
        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, invalid.Result);
        Assert.Equal((uint)WantedSwitchValue.Enabled, invalid.Value);
        Assert.Equal(GemDescriptions, Assert.Single(player.Wanted.Progress.Switches).Key);
    }
}
