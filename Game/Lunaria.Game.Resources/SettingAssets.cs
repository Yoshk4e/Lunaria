using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class SettingAssets
{
    public const string DisabledToggleValue = "2";

    public bool IsToggle(uint key) => _settings.TryGetValue(key, out var row) && row.Type == SettingValueType.Discrete
        && row.OptionId.Count > 0 && _discrete.TryGetValue(row.OptionId[0], out var choices) && choices.OptionDisplay.Count == 2;
    // s_CSM_GSC_GameSettingCenter.lua: LocalCacheInfo.GAME_SETTING_VERSION.
    public const uint CurrentVersion = 1;
    private readonly Dictionary<uint, CSettingConfig> _settings;
    private readonly Dictionary<SettingModule, IReadOnlyList<CSettingConfig>> _settingsByModule;
    private readonly Dictionary<uint, CSettingTypeDiscreteDisplay> _discrete;
    private readonly Dictionary<uint, CSettingTypeInputKeyDisplay> _keys;

    internal SettingAssets(GameData data)
    {
        _settings = data.CSettingConfig.Values.Where(row => row.SaveLevel == SettingSaveLevel.Server).ToDictionary(row => row.Id);
        _discrete = data.CSettingTypeDiscreteDisplay.Values.ToDictionary(row => row.Id);
        _keys = data.CSettingTypeInputKeyDisplay.Values.ToDictionary(row => row.Id);
        if (_settings.Count == 0) throw new ResourceException("C_SettingConfig.json", "no server settings");

        foreach (var row in _settings.Values)
        {
            if (!Enum.IsDefined(row.SubType) || !Enum.IsDefined(row.Type) || !ValidValue(row, row.Default))
                throw new ResourceException("C_SettingConfig.json", $"invalid server setting {row.Id}");
        }
        _settingsByModule = _settings.Values.GroupBy(row => row.SubType)
            .ToDictionary(group => group.Key,
                group => (IReadOnlyList<CSettingConfig>)Array.AsReadOnly(group.OrderBy(row => row.Id).ToArray()));
    }

    public IReadOnlyList<CSettingConfig> OfModule(SettingModule module) => _settingsByModule.GetValueOrDefault(module) ?? [];

    public bool Valid(SettingModule module, uint key, string value) => _settings.TryGetValue(key, out var row)
                                                                       && row.SubType == module && (value.Length == 0 || value == row.Default
                                                                           || row.BEnable != 0 && row.BValid != 0 &&
                                                                           row.BReadOnly.Contains(1U) && ValidValue(row, value));

    public bool IsDefault(uint key, string value) => value.Length == 0 || _settings[key].Default == value;

    private bool ValidValue(CSettingConfig row, string value)
    {
        switch (row.Type)
        {
            case SettingValueType.Discrete:
                return uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var choice)
                       && row.OptionId.Count > 0 && _discrete.TryGetValue(row.OptionId[0], out var options)
                       && choice >= 1 && choice <= options.OptionDisplay.Count;
            case SettingValueType.Float:
                return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                       && double.IsFinite(number) && row.FloatRange.Count == 2
                       && number >= row.FloatRange[0] && number <= row.FloatRange[1];
            case SettingValueType.InputKey:
                return ValidInputKey(row, value);
            default:
                return false;
        }
    }

    private bool ValidInputKey(CSettingConfig row, string value)
    {
        // Locked native defaults may themselves be on the common rebinding blacklist.
        if (value == row.Default) return true;
        if (value.Length == 0 || !value.All(character => char.IsAsciiLetterOrDigit(character) || character == '_')) return false;

        if (row.OptionId.Count > 1 && row.OptionId[1] != 0)
            return _keys.TryGetValue(row.OptionId[1], out var whitelist) && whitelist.KeyList.Contains(value);

        return row.OptionId.Count == 0 || row.OptionId[0] == 0
                                       || _keys.TryGetValue(row.OptionId[0], out var blacklist) && !blacklist.KeyList.Contains(value);
    }
}
