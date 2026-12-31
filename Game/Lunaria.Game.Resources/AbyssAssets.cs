using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class AbyssAssets
{
    private readonly Dictionary<uint, PAbyssTable> _abysses;
    private readonly Dictionary<(uint Abyss, uint Layer), PAbyssLayerTable> _layers;
    private readonly Dictionary<uint, PAbyssRoomTable> _rooms;
    private readonly Dictionary<uint, PAbyssTargetTaskTable> _targets;
    private readonly Dictionary<uint, ActivityWindow> _windows;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly Dictionary<uint, PAbyssLayerTable> _layersByRoom = [];
    private readonly Dictionary<(uint Abyss, uint Id), PAbyssLayerTable> _layersById = [];
    private readonly Dictionary<uint, IReadOnlyList<PAbyssLayerTable>> _layersByAbyss;
    private readonly PAbyssLayerTable[] _layersDescending;
    public IReadOnlyList<PAbyssRewardTable> Rewards { get; }
    public IEnumerable<PAbyssTable> All => _abysses.Values.OrderBy(row => row.Id);

    internal AbyssAssets(GameData data)
    {
        _abysses = data.PAbyssTable.Values.ToDictionary(row => row.Id);
        _layers = data.PAbyssLayerTable.Values.ToDictionary(row => (row.AbyssId, row.LayerIndex));
        _rooms = data.PAbyssRoomTable.Values.ToDictionary(row => row.Id);
        _targets = data.PAbyssTargetTaskTable.Values.ToDictionary(row => row.Id);
        Rewards = data.PAbyssRewardTable.Values.OrderBy(row => row.Star).ThenBy(row => row.Id).ToArray();
        _rewards = Rewards.ToDictionary(row => row.Id, row => data.SystemDrops.RequireFixedRewards(row.Drop));

        _windows = All.ToDictionary(row => row.Id, row => new ActivityWindow(ParseTime(row.StartTime, row.StartTimeType),
            ParseTime(row.EndTime, row.EndTimeType)?.AddSeconds(1)));

        if (_layers.Values.Any(row => !_abysses.ContainsKey(row.AbyssId) || row.LayerIndex == 0 || row.RoomId.Count == 0
                                      || row.RoomId.Any(id => !_rooms.ContainsKey(id)) || row.TargetTasks.Any(id => !_targets.ContainsKey(id))
                                      || row.DungeonTime == 0 || !data.Maps.MapExists(row.MapId))
            || _targets.Values.Any(row => row.TaskType != AbyssTargetType.TimeLimit || row.CostTime == 0)
            || _rooms.Values.Any(row => row.Hp > TeamRatioMax || row.Energy > TeamRatioMax || row.SwitchSkill > TeamRatioMax))
            throw new ResourceException("Abyss", "Invalid native layer, room, map or target definition");

        _layersByAbyss = _layers.Values.GroupBy(row => row.AbyssId).ToDictionary(group => group.Key,
            group => (IReadOnlyList<PAbyssLayerTable>)Array.AsReadOnly(group.OrderBy(row => row.LayerIndex).ToArray()));
        _layersDescending = _layers.Values.OrderByDescending(row => row.Id).ToArray();

        foreach (var layer in _layers.Values)
            foreach (var room in layer.RoomId)
                _layersByRoom.TryAdd(room, layer);
        foreach (var layer in _layers.Values.OrderBy(row => row.LayerIndex))
            _layersById.TryAdd((layer.AbyssId, layer.Id), layer);
    }

    private const uint TeamRatioMax = 10_000;

    public PAbyssTable? Get(uint id) => _abysses.GetValueOrDefault(id);
    public PAbyssRoomTable? RoomById(uint id) => _rooms.GetValueOrDefault(id);
    public PAbyssLayerTable? LayerForRoom(uint room) => _layersByRoom.GetValueOrDefault(room);
    public PAbyssLayerTable? LayerById(uint abyss, uint id) => _layersById.GetValueOrDefault((abyss, id));

    public IEnumerable<IReadOnlyList<uint>> RoomsBefore(PAbyssLayerTable layer) =>
        _layersDescending.SkipWhile(row => row.Id >= layer.Id).Select(row => row.RoomId);

    public ActivityWindow Window(uint id) => _windows[id];

    public IReadOnlyList<PAbyssLayerTable> Layers(uint abyss) =>
        _layersByAbyss.GetValueOrDefault(abyss) ?? [];

    public PAbyssLayerTable? Layer(uint abyss, uint layer) => _layers.GetValueOrDefault((abyss, layer));

    public PAbyssRoomTable? Room(uint abyss, uint layer, uint room) =>
        Layer(abyss, layer) is { } definition && room > 0 && room <= definition.RoomId.Count ? _rooms[definition.RoomId[(int)room - 1]] : null;

    public IReadOnlyList<uint> Targets(uint abyss, uint layer, ulong elapsedMilliseconds) => Layer(abyss, layer)!.TargetTasks
        .Where(id => elapsedMilliseconds <= (ulong)_targets[id].CostTime * 1000).ToArray();

    public IReadOnlyList<ItemGrant> Reward(uint id) => _rewards[id];

    private static DateTimeOffset? ParseTime(string value, uint type)
    {
        if (value.Length == 0) return null;

        var offset = type switch {
            0 => TimeSpan.FromSeconds(GameDay.TimeZoneOffsetSeconds),
            1 => TimeSpan.FromHours(8),
            _ => throw new ResourceException("Abyss schedule", $"Unknown timezone type {type}")
        };
        var time = DateTime.ParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None);
        return new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Unspecified), offset).ToUniversalTime();
    }
}
