using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class MapAssets
{
    private const uint SavepointNpcType = 101;
    private const uint TeleportNpcType = 106;
    // The client treats every point of this template as unlocked (s_CSM_LP_TeleportPoint) and never asks to unlock it.
    private const uint DefaultTeleportTemplate = 241406002;
    // cs_npc.proto encodes both position and rotation at 100 times their native values.
    private const int NpcCoordinateScale = 100;

    private const int OpenWorldType = 1;
    private const int WantedPosterModuleType = 31;
    private const int HomeDecorateModuleType = 52;
    private readonly FrozenDictionary<ulong, PFunctionalNPCTable> _functionalNpcs;

    private readonly FrozenDictionary<ulong, PMapDataTable> _maps;
    private readonly FrozenDictionary<ulong, PSavePointTemplateTable> _savepointTemplates;
    private readonly FrozenDictionary<ulong, (int X, int Y, int Z)> _spawns;

    public MapAssets(
        IReadOnlyDictionary<string, PMapDataTable> maps,
        IEnumerable<PFunctionalNPCTable> functionalNpcs,
        IReadOnlyDictionary<string, PSavePointTemplateTable> savepointTemplates,
        IReadOnlyDictionary<string, PTeleportPointTemplateTable> teleports
    )
    {
        var mapLookup = new Dictionary<ulong, PMapDataTable>();
        var spawns = new Dictionary<ulong, (int X, int Y, int Z)>();

        foreach (var row in maps.Values)
        {
            if (row.BClientOnly != 0)
                continue;

            mapLookup[row.Id] = row;
            // Match TypeConversion.NewProtoVector3Int when the client teleports to DefaultPos.
            spawns[row.Id] = FVectorText.Parse(row.DefaultPos, "P_MapDataTable.json", rounding: MidpointRounding.ToNegativeInfinity);
        }

        _maps = mapLookup.ToFrozenDictionary();
        _spawns = spawns.ToFrozenDictionary();

        var npcLookup = new Dictionary<ulong, PFunctionalNPCTable>();

        foreach (var row in functionalNpcs)
        {
            npcLookup[row.Id] = row;
        }

        MissingNpcPositions = npcLookup.Values
            .Where(npc => string.IsNullOrWhiteSpace(npc.Position) || string.IsNullOrWhiteSpace(npc.Rotation))
            .Select(npc => npc.Id).Order().ToArray();
        foreach (var npcId in MissingNpcPositions)
            npcLookup.Remove(npcId);
        _functionalNpcs = npcLookup.ToFrozenDictionary();

        var templateLookup = new Dictionary<ulong, PSavePointTemplateTable>();

        foreach (var row in savepointTemplates.Values)
        {
            templateLookup[row.Id] = row;
        }

        _savepointTemplates = templateLookup.ToFrozenDictionary();

        if (_maps.Count == 0)
            throw new ResourceException("P_MapDataTable.json", "p_mapdatatable has no server-side maps");

        // Choose the lowest NPC ID with a default savepoint template. The client needs the NPC ID, not the template
        // ID.
        DefaultSavepoints = _functionalNpcs.Values
            .Where(npc => npc.Type == SavepointNpcType && _savepointTemplates.GetValueOrDefault(npc.TemplateId)?.BDefault == true)
            .Select(npc => npc.Id)
            .Order()
            .ToArray();
        DefaultSavepoint = DefaultSavepoints.FirstOrDefault();

        if (DefaultSavepoint == 0)
            throw new ResourceException("P_FunctionalNPCTable.json",
                "no savepoint NPC on any map references a bDefault template");
    }

    public ulong DefaultSavepoint { get; }
    /// <summary>Savepoints the client unlocks by itself (s_CSM_LP_SavePoint:PrepareSavePointTables).</summary>
    public IReadOnlyList<ulong> DefaultSavepoints { get; }
    public IReadOnlyList<ulong> MissingNpcPositions { get; }

    public int SavepointCount => _functionalNpcs.Values.Count(npc => npc.Type == SavepointNpcType);
    public int TeleportCount => _functionalNpcs.Values.Count(npc => npc.Type == TeleportNpcType);
    public int MapCount => _maps.Count;

    public bool MapExists(ulong mapId) => _maps.ContainsKey(mapId);

    public IEnumerable<NpcPos> NpcPositions(IEnumerable<ulong> mapIds)
    {
        var requested = mapIds.ToHashSet();

        return _functionalNpcs.Values.Where(npc => requested.Contains(npc.MapId))
            .OrderBy(npc => npc.Id).Select(ToNpcPosition);
    }

    public IEnumerable<NpcPos> NpcPositionsById(IEnumerable<ulong> npcIds) => npcIds.Distinct().Order()
        .Where(_functionalNpcs.ContainsKey).Select(id => ToNpcPosition(_functionalNpcs[id]));

    private static NpcPos ToNpcPosition(PFunctionalNPCTable npc)
    {
        var pos = FVectorText.Parse(npc.Position, "P_FunctionalNPCTable.json", NpcCoordinateScale);
        var rot = FVectorText.Parse(npc.Rotation, "P_FunctionalNPCTable.json", NpcCoordinateScale);

        return new NpcPos {
            Id = npc.Id,
            Pos = new Vector3Int { X = pos.X, Y = pos.Y, Z = pos.Z },
            Rot = new Vector3Int { X = rot.X, Y = rot.Y, Z = rot.Z }
        };
    }

    public PMapDataTable? Map(ulong mapId) => _maps.GetValueOrDefault(mapId);

    /// <summary>
    /// Whether two maps are regions of one level, which the player crosses without entering a map. Distinct worlds can
    /// reuse the same level asset.
    /// </summary>
    public bool ShareLevel(ulong first, ulong second) => first == second
        || Map(first) is { LevelPath.Length: > 0 } origin && Map(second) is { } target
        && origin.WorldId == target.WorldId && origin.LevelPath == target.LevelPath;

    public (int X, int Y, int Z)? SpawnPos(ulong mapId) =>
        _spawns.TryGetValue(mapId, out var pos) ? pos : null;

    public bool IsPlayable(ulong mapId) => _maps.GetValueOrDefault(mapId)?.BManipulateRole != 0;

    /// <summary>Scripted levels skip the map handshake, so their arrival objectives rely on client reports.</summary>
    public bool IsScriptedWorld(ulong mapId) => Map(mapId) is { } row && row.WorldType != OpenWorldType;

    /// <summary>ModuleType 31 is GameLuaModuleType.WantedPoster in the client's DataEnumTypeConfig.</summary>
    public bool IsWantedPosterMap(ulong mapId) => Map(mapId)?.ModuleType == WantedPosterModuleType;

    /// <summary>ModuleType 52 is GameLuaModuleType.HomeDecorate in the client's DataEnumTypeConfig.</summary>
    public bool IsHouseInteriorMap(ulong mapId) => Map(mapId)?.ModuleType == HomeDecorateModuleType;

    public ulong? SoleMapOfWorld(ulong worldId)
    {
        ulong? sole = null;

        foreach (var row in _maps.Values)
        {
            if (row.WorldId != worldId)
                continue;

            if (sole is not null)
                return null;

            sole = row.Id;
        }

        return sole;
    }

    public bool SavepointExists(ulong id) =>
        _functionalNpcs.TryGetValue(id, out var npc) && npc.Type == SavepointNpcType;

    public bool TeleportExists(ulong id) =>
        _functionalNpcs.TryGetValue(id, out var npc) && npc.Type == TeleportNpcType;

    public bool IsDefaultTeleport(ulong id) => Teleport(id)?.TemplateId == DefaultTeleportTemplate;

    public PFunctionalNPCTable? Savepoint(ulong id) =>
        _functionalNpcs.TryGetValue(id, out var npc) && npc.Type == SavepointNpcType ? npc : null;

    public PFunctionalNPCTable? Teleport(ulong id) =>
        _functionalNpcs.TryGetValue(id, out var npc) && npc.Type == TeleportNpcType ? npc : null;

    public (int X, int Y, int Z)? SavepointPos(ulong id)
    {
        var npc = Savepoint(id);

        if (npc is null)
            return null;

        var offset = FVectorText.Parse(
            _savepointTemplates.GetValueOrDefault(npc.TemplateId)?.LocationOffset ?? "",
            "P_SavePointTemplateTable.json");
        var pos = FVectorText.Parse(npc.Position, "P_FunctionalNPCTable.json");
        return (pos.X + offset.X, pos.Y + offset.Y, pos.Z + offset.Z);
    }
}
