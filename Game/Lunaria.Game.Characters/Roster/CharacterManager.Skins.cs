using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Characters;

public sealed record CharacterSkinSave
{
    public IReadOnlyList<uint> Unlocked { get; init; } = [];
    public IReadOnlyDictionary<ulong, uint> Equipped { get; init; } = new Dictionary<ulong, uint>();
}

public sealed partial class CharacterManager
{
    private readonly TrackedSet<uint> __tracked_unlockedSkins = [];
    [Tracked] private partial TrackedSet<uint> _unlockedSkins { get; }
    private readonly TrackedSortedDictionary<ulong, uint> __tracked_equippedSkins = [];
    [Tracked] private partial TrackedSortedDictionary<ulong, uint> _equippedSkins { get; }

    public CharacterSkinSave SkinSave => new() {
        Unlocked = _unlockedSkins.ToArray(),
        Equipped = _equippedSkins.ToDictionary(row => row.Key, row => row.Value)
    };

    public void LoadSkins(CharacterSkinSave? saved)
    {
        _unlockedSkins.Clear();
        _equippedSkins.Clear();
        if (saved is null) return;

        foreach (var id in saved.Unlocked)
            if (assets.CharacterSkins.Get(id) is { UnlockItemId: not 0 }) _unlockedSkins.Add(id);
        foreach (var (instance, skin) in saved.Equipped)
            if (Get(instance) is { } character && _unlockedSkins.Contains(skin)
                && assets.CharacterSkins.Get(skin)?.CharacterId == character.CharacterId)
                _equippedSkins[instance] = skin;
    }

    public SCCharacterListRsp RosterData() => new() {
        List = { ListData() }, UnlockedSkinIds = { _unlockedSkins }
    };

    public bool HasSkin(uint id) => _unlockedSkins.Contains(id);

    public void UnlockSkin(uint id) => _unlockedSkins.Add(id);

    public uint EquippedSkin(ulong instance) => _equippedSkins.GetValueOrDefault(instance);

    public int ChangeSkin(ulong instance, uint id)
    {
        if (Get(instance) is not { } character) return (int)EnmTextCode.EnmTextCharacterNotExist;

        if (id == 0 || id == assets.CharacterSkins.DefaultFor(character.CharacterId))
        {
            _equippedSkins.Remove(instance);
            return 0;
        }

        if (assets.CharacterSkins.Get(id)?.CharacterId != character.CharacterId)
            return (int)EnmTextCode.EnmTextCharacterSkinNotExist;
        if (!HasSkin(id)) return (int)EnmTextCode.EnmTextCharacterSkinNotUnlock;

        _equippedSkins[instance] = id;
        return 0;
    }
}
