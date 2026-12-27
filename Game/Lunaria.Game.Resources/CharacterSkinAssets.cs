using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class CharacterSkinAssets
{
    private readonly Dictionary<uint, PCharacterSkinTable> _skins;
    private readonly Dictionary<uint, uint> _defaults;
    private readonly Dictionary<uint, PCharacterSkinTable> _tokens;

    internal CharacterSkinAssets(GameData data)
    {
        _skins = data.PCharacterSkinTable.Values.ToDictionary(row => row.Id);
        _defaults = data.PCharacterTable.Values.Where(row => row.DefaultSkinId != 0)
            .ToDictionary(row => row.Id, row => row.DefaultSkinId);
        _tokens = _skins.Values.Where(row => row.UnlockItemId != 0).ToDictionary(row => row.UnlockItemId);

        foreach (var (character, skin) in _defaults)
        {
            if (Get(skin) is null)
                throw new ResourceException("P_CharacterSkinTable.json", $"Invalid default skin {skin} for character {character}");
        }

        foreach (var (item, skin) in _tokens)
        {
            if (!data.Characters.Exists(skin.CharacterId)
                || data.Items.Get(item) is not { UseType: (int)ItemUseType.AddCharacterSkin } token
                || token.Param is not [var target] || target != skin.Id
                || skin.UnlockGainItems.Any(id => !data.Items.Exists(id)))
                throw new ResourceException("P_CharacterSkinTable.json", $"Invalid unlock item or rewards for skin {skin.Id}");
        }
    }

    public PCharacterSkinTable? Get(uint id) => _skins.GetValueOrDefault(id);
    public PCharacterSkinTable? ForToken(uint item) => _tokens.GetValueOrDefault(item);
    public uint DefaultFor(uint character) => _defaults.GetValueOrDefault(character);
}
