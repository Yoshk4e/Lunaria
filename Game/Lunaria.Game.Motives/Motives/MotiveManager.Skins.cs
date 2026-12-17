using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Motives;

public sealed record MotiveAppearance(IReadOnlyDictionary<ulong, uint> Skins, IReadOnlyList<uint> Unlocked);

public sealed partial class MotiveManager
{
    private readonly TrackedDictionary<ulong, uint> __tracked_skins = [];
    [Tracked]
    private partial TrackedDictionary<ulong, uint> _skins { get; }
    private readonly TrackedList<uint> __tracked_unlockedSkins = [];
    [Tracked]
    private partial TrackedList<uint> _unlockedSkins { get; }
    public IReadOnlyList<uint> UnlockedSkins => _unlockedSkins;
    public uint SkinOf(ulong id) => _skins.GetValueOrDefault(id);
    public MotiveAppearance Appearance => new(_skins.ToDictionary(pair => pair.Key, pair => pair.Value), _unlockedSkins.ToArray());

    public void LoadAppearance(MotiveAppearance? appearance)
    {
        _skins.Clear();
        _unlockedSkins.Clear();
        if (appearance is null)
            return;
        foreach (var skin in appearance.Unlocked.Distinct().Where(assets.Motives.SkinExists).Take((int)EnmSizeLimit.MaxMotiveSkinNum))
            _unlockedSkins.Add(skin);
        foreach (var (id, skin) in appearance.Skins)
            if (Get(id) is { } motive && assets.Motives.CheckSkin(motive.MotiveId, motive.BreakLevel, skin, _unlockedSkins) == 0)
                _skins[id] = skin;
    }

    public int ChangeSkin(ulong id, uint skin)
    {
        if (Get(id) is not { } motive)
            return (int)EnmTextCode.EnmTextMotiveUidInvalid;
        var code = assets.Motives.CheckSkin(motive.MotiveId, motive.BreakLevel, skin, _unlockedSkins);
        if (code != 0)
            return code;
        if (skin == 0)
            _skins.Remove(id);
        else
            _skins[id] = skin;
        MarkChanged(motive);
        return 0;
    }
}
