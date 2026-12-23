using System.Text;
using System.Text.Json;
using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record SettingValue(uint Key, string Value);
public sealed record ModuleSettingState(SettingModule Module, uint Version, IReadOnlyList<SettingValue> Values);
public sealed record CustomSettingState(CustomSettingId Key, string Value, uint Version);
public sealed record QuestSettingOverride(uint TaskType, uint TaskId, IReadOnlyList<uint> Keys);

public sealed record SettingState
{
    public uint Version { get; init; } = SettingAssets.CurrentVersion;
    public IReadOnlyList<ModuleSettingState> Modules { get; init; } = [];
    public IReadOnlyList<CustomSettingState> Customs { get; init; } = [];
    public IReadOnlyList<QuestSettingOverride> QuestOverrides { get; init; } = [];
}

public sealed partial class SettingManager(SettingAssets assets) : TrackedObject
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private SettingState __tracked_state = new();
    [Tracked] private partial SettingState _state { get; set; }
    public SettingState State => _state;

    public SCResSetting Query()
    {
        var reply = new SCResSetting { Version = _state.Version };

        foreach (var module in Enum.GetValues<SettingModule>())
        {
            var saved = _state.Modules.FirstOrDefault(row => row.Module == module);
            var values = saved?.Values.ToDictionary(row => row.Key, row => row.Value);
            var data = new ModuleSetting { ModuleType = (uint)module, SubVersion = saved?.Version ?? 0 };

            foreach (var row in assets.OfModule(module))
                data.Settings.Add(new SettingEntry {
                    Key = row.Id, Value = ByteString.CopyFromUtf8(IsQuestOverridden(row.Id) ? SettingAssets.DisabledToggleValue
                        : values?.GetValueOrDefault(row.Id) ?? row.Default)
                });
            reply.Modules.Add(data);
        }

        reply.CustomSettings.AddRange(_state.Customs.Select(row => new CustomSettingEntry {
            Key = (uint)row.Key, Value = ByteString.CopyFromUtf8(row.Value), Version = row.Version
        }));
        return reply;
    }

    public int Set(CSReqSetSetting request)
    {
        if (request.Version != SettingAssets.CurrentVersion
            || request.Changes.Count > (int)EnmSizeLimit.MaxSettingModuleNum
            || request.CustomSettings.Count > (int)EnmSizeLimit.MaxCustomSettingNum)
            return (int)EnmTextCode.EnmTextWrongParam;

        var modules = _state.Modules.ToDictionary(row => row.Module);
        var customs = _state.Customs.ToDictionary(row => row.Key);
        var seenModules = new HashSet<SettingModule>();
        var seenCustoms = new HashSet<CustomSettingId>();

        foreach (var change in request.Changes)
        {
            var module = (SettingModule)change.ModuleType;

            if (!Enum.IsDefined(module) || !seenModules.Add(module)
                                        || change.Settings.Count > (int)EnmSizeLimit.MaxSettingModuleEntryNum)
                return (int)EnmTextCode.EnmTextWrongParam;

            var previous = modules.GetValueOrDefault(module);
            if (change.SubVersion < (previous?.Version ?? 0)) return (int)EnmTextCode.EnmTextWrongParam;

            var values = previous?.Values.ToDictionary(row => row.Key, row => row.Value) ?? [];
            var seenKeys = new HashSet<uint>();

            foreach (var entry in change.Settings)
            {
                if (!seenKeys.Add(entry.Key) || !TryText(entry.Value, EnmSizeLimit.MaxSettingValueLen, out var value)
                                             || !assets.Valid(module, entry.Key, value)) return (int)EnmTextCode.EnmTextWrongParam;
                if (IsQuestOverridden(entry.Key) && value != SettingAssets.DisabledToggleValue)
                    return (int)EnmTextCode.EnmTextWrongParam;
                if (IsQuestOverridden(entry.Key)) continue;
                if (IsQuestOverridden(entry.Key)) continue;

                if (assets.IsDefault(entry.Key, value)) values.Remove(entry.Key);
                else values[entry.Key] = value;
            }

            modules[module] = new(module, change.SubVersion,
                values.OrderBy(row => row.Key).Select(row => new SettingValue(row.Key, row.Value)).ToArray());
        }

        foreach (var entry in request.CustomSettings)
        {
            var key = (CustomSettingId)entry.Key;

            if (!Enum.IsDefined(key) || !seenCustoms.Add(key)
                                     || entry.Version < (customs.GetValueOrDefault(key)?.Version ?? 0)
                                     || !TryText(entry.Value, EnmSizeLimit.MaxCustomSettingValueLen, out var value) || !ValidJson(value))
                return (int)EnmTextCode.EnmTextWrongParam;

            if (value.Length == 0) customs.Remove(key);
            else customs[key] = new(key, value, entry.Version);
        }
        if (customs.Count > (int)EnmSizeLimit.MaxCustomSettingNum) return (int)EnmTextCode.EnmTextWrongParam;

        _state = new SettingState {
            QuestOverrides = _state.QuestOverrides,
            Version = request.Version,
            Modules = modules.Values.OrderBy(row => row.Module).ToArray(),
            Customs = customs.Values.OrderBy(row => row.Key).ToArray()
        };
        return 0;
    }

    public void Load(SettingState? saved)
    {
        _state = new();

        if (saved is not null)
        {
            var request = new CSReqSetSetting { Version = saved.Version };

            foreach (var module in saved.Modules)
            {
                var data = new ModuleSetting { ModuleType = (uint)module.Module, SubVersion = module.Version };

                data.Settings.AddRange(module.Values.Select(row => new SettingEntry { Key = row.Key, Value = ByteString.CopyFromUtf8(row.Value) }));
                request.Changes.Add(data);
            }

            request.CustomSettings.AddRange(saved.Customs.Select(row => new CustomSettingEntry {
                Key = (uint)row.Key, Value = ByteString.CopyFromUtf8(row.Value), Version = row.Version
            }));
            if (Set(request) != 0) throw new InvalidDataException("Invalid saved client settings");
        }
        if (saved is not null)
        {
            if (saved.QuestOverrides.DistinctBy(row => (row.TaskType, row.TaskId)).Count() != saved.QuestOverrides.Count
                || saved.QuestOverrides.Any(row => row.TaskType == 0 || row.TaskId == 0 || row.Keys.Count == 0
                    || row.Keys.Distinct().Count() != row.Keys.Count || row.Keys.Any(key => !assets.IsToggle(key))))
                throw new InvalidDataException("Invalid saved quest setting overrides");
            _state = _state with { QuestOverrides = saved.QuestOverrides };
        }
        AcceptLoadedState();
    }

    private bool IsQuestOverridden(uint key) => _state.QuestOverrides.Any(row => row.Keys.Contains(key));

    public int OverrideForQuest(uint type, uint task, IReadOnlyList<uint> keys)
    {
        if (keys.Count == 0 || keys.Any(key => !assets.IsToggle(key))) return (int)EnmTextCode.EnmTextInvalidArgs;
        var previous = _state.QuestOverrides.FirstOrDefault(row => row.TaskType == type && row.TaskId == task);
        var merged = (previous?.Keys ?? []).Concat(keys).Distinct().Order().ToArray();
        var others = _state.QuestOverrides.Where(row => row.TaskType != type || row.TaskId != task);
        _state = _state with { QuestOverrides = others.Append(new(type, task, merged)).ToArray() };
        return 0;
    }

    public bool ReleaseQuest(uint type, uint task)
    {
        var remaining = _state.QuestOverrides.Where(row => row.TaskType != type || row.TaskId != task).ToArray();
        if (remaining.Length == _state.QuestOverrides.Count) return false;
        _state = _state with { QuestOverrides = remaining };
        return true;
    }

    private static bool TryText(ByteString bytes, EnmSizeLimit limit, out string value)
    {
        value = "";
        if (bytes.Length > (int)limit) return false;

        try
        {
            value = StrictUtf8.GetString(bytes.Span);
            return !value.Any(char.IsControl);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    private static bool ValidJson(string value)
    {
        if (value.Length == 0) return true;

        try
        {
            using var document = JsonDocument.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
