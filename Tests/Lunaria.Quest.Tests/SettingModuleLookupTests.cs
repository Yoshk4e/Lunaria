using System.Text.Json;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SettingModuleLookupTests(QuestGameplayFixture fixture)
{
    private readonly CSettingConfig[] _rows = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, CSettingConfig>>>(
        File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", "C_SettingConfig.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!["C_SettingConfig"].Values.ToArray();
    private SettingAssets Assets => fixture.Data.Settings;

    [Fact]
    public void ModuleIndexKeepsSortedServerSettings()
    {
        Assert.Contains(_rows, row => row.SaveLevel == SettingSaveLevel.Server);
        Assert.Contains(_rows, row => row.SaveLevel == SettingSaveLevel.Local);
        foreach (var module in Enum.GetValues<SettingModule>())
        {
            var expected = _rows.Where(row => row.SaveLevel == SettingSaveLevel.Server && row.SubType == module)
                .OrderBy(row => row.Id).Select(row => row.Id);

            Assert.Equal(expected, Assets.OfModule(module).Select(row => row.Id));
        }
    }

    [Fact]
    public void ModuleListsAreCachedAndReadOnly()
    {
        foreach (var module in Enum.GetValues<SettingModule>().Where(module => Assets.OfModule(module).Count > 0))
        {
            var settings = Assets.OfModule(module);

            Assert.Same(settings, Assets.OfModule(module));
            Assert.Throws<NotSupportedException>(() => ((IList<CSettingConfig>)settings).Clear());
        }
    }

    [Fact]
    public void UnknownModulesHaveNoSettings()
    {
        Assert.Empty(Assets.OfModule((SettingModule)uint.MaxValue));
    }

    [Fact]
    public void QueryKeepsModulesAndDefaultValues()
    {
        var reply = new SettingManager(Assets).Query();

        Assert.Equal(Enum.GetValues<SettingModule>().Select(module => (uint)module), reply.Modules.Select(module => module.ModuleType));
        foreach (var module in reply.Modules)
        {
            var expected = _rows.Where(row => row.SaveLevel == SettingSaveLevel.Server && (uint)row.SubType == module.ModuleType)
                .OrderBy(row => row.Id).ToArray();

            Assert.Equal(expected.Select(row => row.Id), module.Settings.Select(row => row.Key));
            Assert.Equal(expected.Select(row => row.Default), module.Settings.Select(row => row.Value.ToStringUtf8()));
        }
    }

    private CSettingConfig EditableToggle() => _rows.First(row => row.SaveLevel == SettingSaveLevel.Server
        && Assets.IsToggle(row.Id) && row.Default != SettingAssets.DisabledToggleValue
        && Assets.Valid(row.SubType, row.Id, SettingAssets.DisabledToggleValue));

    private static string Value(SettingManager manager, CSettingConfig setting) => manager.Query().Modules
        .Single(module => module.ModuleType == (uint)setting.SubType).Settings.Single(row => row.Key == setting.Id).Value.ToStringUtf8();

    [Fact]
    public void SavedValuesRemainLiveAcrossReloads()
    {
        var manager = new SettingManager(Assets);
        var setting = EditableToggle();
        var catalog = Assets.OfModule(setting.SubType);
        Assert.Equal(setting.Default, Value(manager, setting));
        manager.Load(new SettingState {
            Modules = [new(setting.SubType, 1, [new(setting.Id, SettingAssets.DisabledToggleValue)])]
        });

        Assert.Equal(SettingAssets.DisabledToggleValue, Value(manager, setting));
        manager.Load(new SettingState());
        Assert.Equal(setting.Default, Value(manager, setting));
        Assert.Same(catalog, Assets.OfModule(setting.SubType));
    }

    [Fact]
    public void QuestOverridesRemainLive()
    {
        const uint quest = 11233701;
        var manager = new SettingManager(Assets);
        var setting = EditableToggle();

        Assert.Equal(setting.Default, Value(manager, setting));
        Assert.Equal(0, manager.OverrideForQuest(TaskAssets.POIQuest, quest, [setting.Id]));
        Assert.Equal(SettingAssets.DisabledToggleValue, Value(manager, setting));
        Assert.True(manager.ReleaseQuest(TaskAssets.POIQuest, quest));
        Assert.Equal(setting.Default, Value(manager, setting));
    }

    [Fact]
    public void ValidationKeepsModuleBoundaries()
    {
        foreach (var setting in _rows.Where(row => row.SaveLevel == SettingSaveLevel.Server))
        {
            var otherModule = Enum.GetValues<SettingModule>().First(module => module != setting.SubType);

            Assert.True(Assets.Valid(setting.SubType, setting.Id, setting.Default));
            Assert.False(Assets.Valid(otherModule, setting.Id, setting.Default));
        }
    }
}
