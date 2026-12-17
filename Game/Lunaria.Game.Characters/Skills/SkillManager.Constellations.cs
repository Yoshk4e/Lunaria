using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Characters;

public sealed partial class SkillManager
{
    private readonly TrackedSortedDictionary<ulong, uint> __tracked_constellations = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, uint> _constellations { get; }
    public IReadOnlyDictionary<ulong, uint> Constellations => _constellations;
    public uint ConstellationLevel(ulong id) => _constellations.GetValueOrDefault(id);

    public void LoadConstellations(IReadOnlyDictionary<ulong, uint> levels, CharacterManager characters)
    {
        _constellations.Clear();
        foreach (var (id, level) in levels)
            if (characters.Get(id) is { } character && level > 0 && level <= assets.Constellations.MaxLevel(character.CharacterId))
                _constellations[id] = level;
    }

    public int CheckConstellation(ulong id, uint point, CharacterManager characters)
    {
        if (characters.Get(id) is not { } character)
            return (int)EnmTextCode.EnmTextCharacterNotExist;
        if (!assets.Constellations.Exists(character.CharacterId, point))
            return (int)EnmTextCode.EnmTextWrongParam;
        var current = ConstellationLevel(id);
        if (point <= current)
            return (int)EnmTextCode.EnmTextConstellationPointAlreadyActive;
        return point == current + 1 ? 0 : (int)EnmTextCode.EnmTextConstellationPrePointNotActive;
    }

    public int ActivateConstellation(ulong id, uint point, CharacterManager characters)
    {
        var code = CheckConstellation(id, point, characters);
        if (code == 0)
            _constellations[id] = point;
        return code;
    }

    public ConstellationElem ConstellationData(ulong id, uint character) => new() {
        UniqueId = id,
        Points = { Enumerable.Range(1, checked((int)assets.Constellations.MaxLevel(character)))
            .Select(point => (uint)point <= ConstellationLevel(id) ? (uint)point : 0u) }
    };
}
