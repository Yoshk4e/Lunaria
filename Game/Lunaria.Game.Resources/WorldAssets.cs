using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WorldAssets
{
    private readonly Dictionary<ulong, ulong> _parents;

    internal WorldAssets(IReadOnlyDictionary<string, CWorldData> worlds, IEnumerable<PMapDataTable> maps)
    {
        _parents = worlds.Values.ToDictionary(row => row.Id, row => row.BelongWorldId == 0 ? row.Id : row.BelongWorldId);
        if (_parents.Count == 0) throw new ResourceException("C_WorldData.json", "no worlds");

        foreach (var (world, parent) in _parents)
        {
            if (!_parents.TryGetValue(parent, out var root) || root != parent)
                throw new ResourceException("C_WorldData.json", $"world {world} has an invalid parent {parent}");
        }

        // Story and dungeon worlds have maps but no C_WorldData row. Lua GetCurParentWorldID uses their own ID.
        foreach (var map in maps)
            _parents.TryAdd(map.WorldId, map.WorldId);
    }

    public ulong? ParentWorld(ulong world) => _parents.TryGetValue(world, out var parent) ? parent : null;
}
