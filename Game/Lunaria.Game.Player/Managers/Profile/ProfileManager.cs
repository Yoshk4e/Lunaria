using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record ProfileUnlock(ProfileCosmetic Kind, uint Id);
public sealed record ProfilePlatform(EnmPlatID Platform, string ChannelName, string ChannelUid, string ChannelUsername);

public sealed record ProfileState
{
    public bool Initialized { get; init; }
    public uint HeadIcon { get; init; }
    public uint HeadFrame { get; init; }
    public uint Title { get; init; }
    public uint Decoration { get; init; }
    public string Introduction { get; init; } = "";
    public IReadOnlyList<ulong> Characters { get; init; } = [];
    public IReadOnlyList<ProfileUnlock> Unlocks { get; init; } = [];
    public IReadOnlyList<uint> MotiveTypes { get; init; } = [];
    public IReadOnlyDictionary<EnmFriendSettingType, int> Settings { get; init; } = new Dictionary<EnmFriendSettingType, int>();
    public ProfilePlatform Platform { get; init; } = new(EnmPlatID.EnmPidUnknown, "", "", "");
}

public sealed partial class ProfileManager(ProfileAssets assets) : TrackedObject
{
    private ProfileState __tracked_state = new();
    [Tracked] private partial ProfileState _state { get; set; }
    public ProfileState State => _state;

    public void Load(ProfileState? saved)
    {
        _state = saved ?? new();

        if (_state.Unlocks.Any(unlock => !assets.Exists(unlock.Kind, unlock.Id))
            || _state.Unlocks.Distinct().Count() != _state.Unlocks.Count
            || _state.Characters.Count > assets.DisplayCharacterLimit || _state.Characters.Distinct().Count() != _state.Characters.Count
            || _state.Settings.Any(setting => !ValidSetting(setting.Key, setting.Value)) || !Enum.IsDefined(_state.Platform.Platform))
            throw new InvalidDataException("Invalid saved profile");

        if (_state.Initialized && Enum.GetValues<ProfileCosmetic>().Any(kind => !CanEquip(kind, Equipped(kind))))
            throw new InvalidDataException("Saved profile equips a locked cosmetic");

        AcceptLoadedState();
    }

    public void Initialize(EnmGender gender)
    {
        if (_state.Initialized) return;

        if (gender is not (EnmGender.Male or EnmGender.Female)) throw new InvalidOperationException("A profile requires a named role");

        var unlocks = _state.Unlocks.ToHashSet();

        foreach (var kind in Enum.GetValues<ProfileCosmetic>())
        {
            foreach (var id in assets.DefaultUnlocks(kind)) unlocks.Add(new(kind, id));
            var selected = assets.Default(kind, gender);
            if (selected != 0) unlocks.Add(new(kind, selected));
        }

        _state = _state with {
            Initialized = true,
            HeadIcon = assets.Default(ProfileCosmetic.HeadIcon, gender),
            HeadFrame = assets.Default(ProfileCosmetic.HeadFrame, gender),
            Title = assets.Default(ProfileCosmetic.Title, gender),
            Decoration = assets.Default(ProfileCosmetic.Decoration, gender),
            Unlocks = unlocks.OrderBy(row => row.Kind).ThenBy(row => row.Id).ToArray()
        };
    }

    public IReadOnlyList<int> Unlocked(ProfileCosmetic kind) =>
        _state.Unlocks.Where(row => row.Kind == kind).Select(row => checked((int)row.Id)).Order().ToArray();

    public bool Unlock(ProfileCosmetic kind, uint id)
    {
        if (!assets.Exists(kind, id)) throw new InvalidOperationException($"Unknown {kind} cosmetic {id}");

        var unlock = new ProfileUnlock(kind, id);
        if (_state.Unlocks.Contains(unlock)) return false;

        _state = _state with { Unlocks = _state.Unlocks.Append(unlock).OrderBy(row => row.Kind).ThenBy(row => row.Id).ToArray() };
        return true;
    }

    private bool CanEquip(ProfileCosmetic kind, uint id) => kind == ProfileCosmetic.Title && id == 0 || _state.Unlocks.Contains(new(kind, id));

    public int Equip(ProfileCosmetic kind, int id)
    {
        if (kind == ProfileCosmetic.HeadIcon && Setting(EnmFriendSettingType.FriendSettingPsCommunicationRestricted) != 0)
            return (int)EnmTextCode.EnmTextProfilePsCommunicationRestricted;
        if (id < 0 || !CanEquip(kind, (uint)id)) return (int)EnmTextCode.EnmTextProfileDecorationNotUnlocked;

        _state = kind switch {
            ProfileCosmetic.HeadIcon => _state with { HeadIcon = (uint)id },
            ProfileCosmetic.HeadFrame => _state with { HeadFrame = (uint)id },
            ProfileCosmetic.Title => _state with { Title = (uint)id },
            ProfileCosmetic.Decoration => _state with { Decoration = (uint)id },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return 0;
    }

    public uint Equipped(ProfileCosmetic kind) => kind switch {
        ProfileCosmetic.HeadIcon => _state.HeadIcon,
        ProfileCosmetic.HeadFrame => _state.HeadFrame,
        ProfileCosmetic.Title => _state.Title,
        ProfileCosmetic.Decoration => _state.Decoration,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public int ChangeCharacters(IReadOnlyList<ulong> ids, Func<ulong, bool> owned)
    {
        if (ids.Count > assets.DisplayCharacterLimit) return (int)EnmTextCode.EnmTextProfileDisplayCharacterOverflow;
        if (ids.Distinct().Count() != ids.Count || ids.Any(id => !owned(id))) return (int)EnmTextCode.EnmTextProfileDisplayCharacterNotOwned;

        _state = _state with { Characters = ids.ToArray() };
        return 0;
    }

    public void SetIntroduction(string value) => _state = _state with { Introduction = value };

    public void SetPlatform(ProfilePlatform value)
    {
        if (value != _state.Platform) _state = _state with { Platform = value };
    }

    public void RecordMotives(IEnumerable<uint> types)
    {
        var all = _state.MotiveTypes.Concat(types).Distinct().Order().ToArray();
        if (all.Length != _state.MotiveTypes.Count) _state = _state with { MotiveTypes = all };
    }

    public static bool ValidSetting(EnmFriendSettingType type, int value) => type != EnmFriendSettingType.FriendSettingNone &&
                                                                             Enum.IsDefined(type)
                                                                             && (type == EnmFriendSettingType.FriendSettingProfileVisibility ?
                                                                                 Enum.IsDefined((EnmProfileVisibility)value) :
                                                                                 value is 0 or 1);

    public int Setting(EnmFriendSettingType type) => _state.Settings.TryGetValue(type, out var value) ? value : DefaultSetting(type);

    public static int DefaultSetting(EnmFriendSettingType type) => type switch {
        EnmFriendSettingType.FriendSettingAllowRecommend or EnmFriendSettingType.FriendSettingAllowBeApplied
            or EnmFriendSettingType.FriendSettingRecvSysRecommend or EnmFriendSettingType.FriendSettingAllowChat => 1,
        EnmFriendSettingType.FriendSettingPsCrossPlayRestricted or EnmFriendSettingType.FriendSettingPsCommunicationRestricted
            or EnmFriendSettingType.FriendSettingSdkSocialRestricted or EnmFriendSettingType.FriendSettingProfileVisibility => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public int SetSetting(EnmFriendSettingType type, int value)
    {
        if (!ValidSetting(type, value)) return (int)EnmTextCode.EnmTextFriendSettingTypeInvalid;
        if (Setting(type) == value) return 0;

        var settings = _state.Settings.ToDictionary(pair => pair.Key, pair => pair.Value);
        settings[type] = value;
        _state = _state with { Settings = settings };
        return 0;
    }

    public IReadOnlyList<FriendSettingData> Settings() => Enum.GetValues<EnmFriendSettingType>()
        .Where(type => type != EnmFriendSettingType.FriendSettingNone).Select(type => SettingData(type)).ToArray();

    public FriendSettingData SettingData(EnmFriendSettingType type) => new() { SettingType = (int)type, Value = Setting(type) };
}
