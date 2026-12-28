using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class ProfileAssets
{
    private readonly Dictionary<ProfileConstant, uint> _constants;
    private readonly Dictionary<ProfileCosmetic, Dictionary<uint, bool>> _cosmetics;
    private readonly PWhiteSpaceCodePointTable[] _spaces;
    private readonly PDoubleWidthCodePointTable[] _doubleWidth;

    internal ProfileAssets(GameData data)
    {
        _spaces = data.PWhiteSpaceCodePointTable.Values.ToArray();
        _doubleWidth = data.PDoubleWidthCodePointTable.Values.ToArray();
        _constants = data.PProfileConstConfig.Values.ToDictionary(row => row.Key, row => uint.Parse(row.Value, CultureInfo.InvariantCulture));

        _cosmetics = new() {
            [ProfileCosmetic.HeadIcon] = data.PHeadIconTable.Values.ToDictionary(row => row.Id, row => row.DefaultUnlock),
            [ProfileCosmetic.HeadFrame] = data.PHeadFrameTable.Values.ToDictionary(row => row.Id, row => row.DefaultUnlock),
            [ProfileCosmetic.Title] = data.PTitleTable.Values.ToDictionary(row => row.Id, row => row.DefaultUnlock),
            [ProfileCosmetic.Decoration] = data.PProfileDecorationTable.Values.ToDictionary(row => row.Id, row => row.DefaultUnlock)
        };

        foreach (var key in Enum.GetValues<ProfileConstant>())
            if (key != ProfileConstant.ChangeFamilyNameIntervalSeconds && !_constants.ContainsKey(key))
                throw new ResourceException("P_ProfileConstConfig.json", $"missing {key}");

        foreach (var kind in Enum.GetValues<ProfileCosmetic>())
        {
            if (_cosmetics[kind].Count == 0) throw new ResourceException("profile tables", $"empty {kind} catalog");

            foreach (var id in _cosmetics[kind].Keys)
            {
                if (data.Items.Get(id) is not {} item) throw new ResourceException("profile tables", $"missing cosmetic item {id}");

                if (item.Param is not [var target] || !Exists(kind, target))
                    throw new ResourceException("profile tables", $"item {id} references an invalid {kind} unlock");
            }
        }

        foreach (var gender in new[] { EnmGender.Male, EnmGender.Female })
        foreach (var kind in Enum.GetValues<ProfileCosmetic>())
            if (Default(kind, gender) is var id && id != 0 && !Exists(kind, id))
                throw new ResourceException("P_ProfileConstConfig.json", $"invalid default {kind} {id}");
    }

    public uint NameLength => _constants[ProfileConstant.NameLengthLimit];
    public uint NameBytes => _constants[ProfileConstant.NameByteLengthLimit];
    public TimeSpan RenameInterval => TimeSpan.FromSeconds(_constants[ProfileConstant.ChangeNameIntervalSeconds]);

    // The client uses 72 hours when the family-name interval is absent.
    public TimeSpan SecondRenameInterval => _constants.TryGetValue(ProfileConstant.ChangeFamilyNameIntervalSeconds, out var seconds)
        ? TimeSpan.FromSeconds(seconds)
        : TimeSpan.FromHours(72);

    public uint IntroductionLength(bool playStation) =>
        _constants[playStation ? ProfileConstant.PSIntroductionLengthLimit : ProfileConstant.IntroductionLengthLimit];

    public uint IntroductionBytes(bool playStation) =>
        _constants[playStation ? ProfileConstant.PSIntroductionByteLengthLimit : ProfileConstant.IntroductionByteLengthLimit];

    public uint IntroductionNumbers => _constants[ProfileConstant.PSIntroductionNumberLengthLimit];

    public uint? IntroductionCharacterWeight(int codePoint, RoleNamingAssets characters)
    {
        if (characters.CharacterWeight(codePoint) is null &&
            !_spaces.Any(range => codePoint >= range.CodePointBegin && codePoint <= range.CodePointEnd))
            return null;

        return _doubleWidth.Any(range => codePoint >= range.CodePointBegin && codePoint <= range.CodePointEnd) ? 2u : 1u;
    }

    public uint DisplayCharacterLimit => _constants[ProfileConstant.DisplayCharacterCountLimit];
    public bool Exists(ProfileCosmetic kind, uint id) => _cosmetics[kind].ContainsKey(id);

    public IReadOnlyList<uint> DefaultUnlocks(ProfileCosmetic kind) =>
        _cosmetics[kind].Where(row => row.Value).Select(row => row.Key).Order().ToArray();

    public uint Default(ProfileCosmetic kind, EnmGender gender) => _constants[kind switch {
        ProfileCosmetic.HeadIcon => gender == EnmGender.Female ? ProfileConstant.DefaultHeadIconFemale : ProfileConstant.DefaultHeadIconMale,
        ProfileCosmetic.HeadFrame => ProfileConstant.DefaultHeadFrame,
        ProfileCosmetic.Title => ProfileConstant.DefaultTitle,
        ProfileCosmetic.Decoration => ProfileConstant.DefaultProfileDecoration,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    }];
}
