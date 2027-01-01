using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class DungeonAssets
{
    private readonly Dictionary<ulong, PRepeatableDungeonsTable> _dungeons;
    private readonly Dictionary<ulong, PHordeTable> _hordes;
    private readonly Dictionary<uint, PDungeonsTypeTable> _types;
    private readonly Dictionary<uint, PRepeatableDungeonsGroupTable> _groups;
    private readonly Dictionary<ulong, ulong> _battleFields;
    private readonly HashSet<ulong> _dungeonMaps;

    public DungeonAssets(
        IReadOnlyDictionary<string, PRepeatableDungeonsTable> dungeons,
        IReadOnlyDictionary<string, PDungeonsTypeTable> types,
        IReadOnlyDictionary<string, PHordeTable> hordes,
        IReadOnlyDictionary<string, CRepeatableDungeonsBattleTable> battles,
        IReadOnlyDictionary<string, PRepeatableDungeonsGroupTable> groups,
        DungeonRewardAssets rewards
    )
    {
        _dungeons = dungeons.Values.ToDictionary(row => row.Id);
        _types = types.Values.ToDictionary(row => row.Id);
        _hordes = hordes.Values.ToDictionary(row => row.Id);
        _groups = groups.Values.ToDictionary(row => row.Id);
        _battleFields = battles.Values.ToDictionary(row => (ulong)row.Id, row => row.BattleFieldId);

        if (_dungeons.Count == 0 || _types.Count == 0)
            throw new ResourceException("P_RepeatableDungeonsTable.json", "Dungeon catalog is empty.");

        foreach (var dungeon in _dungeons.Values)
        {
            if (!_types.ContainsKey(dungeon.DungeonTypeId) || !_groups.ContainsKey(dungeon.DungeonGroupId))
                throw new ResourceException("P_RepeatableDungeonsTable.json", $"Unknown type instance or group on dungeon {dungeon.Id}.");

            if (dungeon.BattleId.Any(id => id > uint.MaxValue))
                throw new ResourceException("P_RepeatableDungeonsTable.json",
                    $"Dungeon {dungeon.Id} cannot fit the current-data battle field.");

            foreach (var drop in dungeon.RewardDrop.Append(dungeon.FirstPassRewardDrop).Where(id => id != 0))
                if (!rewards.Exists(drop))
                    throw new ResourceException("S_DungeonDropTable.json", $"Dungeon {dungeon.Id} references missing payout {drop}.");
        }

        Dungeons = Array.AsReadOnly(_dungeons.Values.OrderBy(row => row.Id).ToArray());
        TypeInstances = Array.AsReadOnly(_types.Values.OrderBy(row => row.Id).ToArray());
        Groups = Array.AsReadOnly(_groups.Values.OrderBy(row => row.Id).ToArray());
        _dungeonMaps = _dungeons.Values.Select(row => row.MapId).ToHashSet();
    }

    public IReadOnlyList<PRepeatableDungeonsTable> Dungeons { get; }
    public IReadOnlyList<PDungeonsTypeTable> TypeInstances { get; }
    public IReadOnlyList<PRepeatableDungeonsGroupTable> Groups { get; }
    public PRepeatableDungeonsTable? Dungeon(ulong id) => _dungeons.GetValueOrDefault(id);
    public PDungeonsTypeTable? TypeInstance(uint id) => _types.GetValueOrDefault(id);
    public PDungeonsTypeTable? TypeForDungeon(ulong id) => Dungeon(id) is {} row ? TypeInstance(row.DungeonTypeId) : null;
    public PRepeatableDungeonsGroupTable? Group(uint id) => _groups.GetValueOrDefault(id);
    public DungeonKind? KindOf(ulong id) => TypeForDungeon(id)?.Type;
    public bool IsDungeonMap(ulong mapId) => _dungeonMaps.Contains(mapId);
    public PHordeTable? Horde(ulong id) => KindOf(id) == DungeonKind.ZombieWave ? _hordes.GetValueOrDefault(id) : null;

    public bool FightsOn(ulong dungeonId, uint fieldId) => Dungeon(dungeonId)?.BattleId.Any(battle =>
        battle == fieldId || _battleFields.GetValueOrDefault(battle) == fieldId) == true;

    public bool BattleMatches(ulong battle, uint fieldId) => battle == fieldId || _battleFields.GetValueOrDefault(battle) == fieldId;
}
