using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class StarterAssets
{
    private readonly uint[] _characters;
    private readonly ItemGrant[] _currency;
    private readonly GlobalConfigAssets _globalConfig;
    private readonly ItemGrant[] _items;
    private readonly MapAssets _maps;
    private readonly SPlayerIniTable _row;
    private readonly uint[] _team;
    private readonly uint _femaleMainCharacter;
    private readonly uint _maleMainCharacter;
    private readonly uint _defaultMainCharacter;

    public StarterAssets(
        IReadOnlyDictionary<string, SPlayerIniTable> players,
        MapAssets maps,
        ItemAssets items,
        CharacterAssets characters,
        GlobalConfigAssets globalConfig,
        TaskAssets tasks,
        IReadOnlyDictionary<string, PCharacterConstConfig> constants
    )
    {
        _row = players.Values.FirstOrDefault(r => r.Id == 1)
               ?? throw new ResourceException("S_PlayerIniTable.json", "s_playerinitable row 1 is missing");

        if (_row.Task.Any(id => !tasks.TaskExists(TaskAssets.QuestMain, id))
            || _row.PoiTask.Any(id => !tasks.TaskExists(TaskAssets.POIQuest, id)))
            throw new ResourceException("S_PlayerIniTable.json", "initial quests must reference known tasks in their namespace");

        GameTime = ParseTod(_row.Tod);
        _maps = maps;
        _globalConfig = globalConfig;
        var characterConstants = new ConstantTable<CharacterConstant, uint>("P_CharacterConstConfig.json",
            constants.Values.ToDictionary(row => row.Key, row => row.Value));
        _femaleMainCharacter = characterConstants[CharacterConstant.FemaleMainCharacterID];
        _maleMainCharacter = characterConstants[CharacterConstant.MaleMainCharacterID];
        if (_femaleMainCharacter == _maleMainCharacter || characters.Get(_femaleMainCharacter) is null
            || characters.Get(_maleMainCharacter) is null)
            throw new ResourceException("P_CharacterConstConfig.json", "both protagonists need character and skill-group rows");

        var grants = ParseItemColumn(_row.ItemId);
        _currency = grants.Where(g => items.IsCurrency(g.ItemId)).ToArray();
        _items = grants.Where(g => !items.IsCurrency(g.ItemId)).ToArray();

        if (_currency.Length == 0)
            throw new ResourceException("S_PlayerIniTable.json",
                "s_playerinitable grants no currency; p_itemtable lists none of its items as Use_Type 9");

        CoinMoneyType = items.MoneyTypeOf(_currency[0].ItemId)!.Value;

        _characters = _row.CharacterId
            .Where(characters.Exists)
            .Distinct()
            .ToArray();

        if (_characters.Length == 0)
            throw new ResourceException("S_PlayerIniTable.json",
                "s_playerinitable grants no known characters");

        _defaultMainCharacter = _characters.FirstOrDefault(IsMainCharacter);
        if (_defaultMainCharacter == 0)
            throw new ResourceException("S_PlayerIniTable.json", "starter roster has no protagonist");

        _team = _row.TeamInfo.Where(_characters.Contains).Distinct().ToArray();

        MapId = StorySpawnMap(maps, tasks)
            ?? throw new ResourceException("P_TaskActions_QuestMain.json", "the opening quest has no unique starting map");

        if (!maps.MapExists(MapId) || maps.SpawnPos(MapId) is not { } spawn)
            throw new ResourceException("P_MapDataTable.json",
                $"p_mapdatatable has no server-side row for the fresh spawn map {MapId}");

        SpawnPos = spawn;
    }

    public IReadOnlyList<ItemGrant> Items => _items;

    public IReadOnlyList<ItemGrant> CurrencyGrants => _currency;

    public ItemGrant Currency => _currency[0];

    public int CoinMoneyType { get; }

    public IReadOnlyList<uint> Characters => _characters;

    public IReadOnlyList<uint> Team => _team;

    public IReadOnlyList<uint> InitialTasks(uint type) => type switch {
        TaskAssets.QuestMain => _row.Task,
        TaskAssets.POIQuest => _row.PoiTask,
        _ => []
    };

    public bool IsMainCharacter(uint id) => id == _femaleMainCharacter || id == _maleMainCharacter;

    public uint MainCharacter(EnmGender gender) => gender switch {
        EnmGender.Male => _maleMainCharacter,
        EnmGender.Female => _femaleMainCharacter,
        _ => _defaultMainCharacter
    };

    public IReadOnlyList<uint> CharactersFor(EnmGender gender) => AdaptProtagonist(_characters, gender);

    public IReadOnlyList<uint> TeamFor(EnmGender gender) => AdaptProtagonist(_team, gender);

    private IReadOnlyList<uint> AdaptProtagonist(IEnumerable<uint> characters, EnmGender gender) =>
        characters.Select(id => IsMainCharacter(id) ? MainCharacter(gender) : id).Distinct().ToArray();

    public int Satiety => (int)_row.Satiety;

    public int Stamina => _globalConfig.StaminaRegenMax;

    /// <summary>Save_Point is an index. Resolve the default savepoint template to an NPC ID instead.</summary>
    public ulong Savepoint => _maps.DefaultSavepoint;

    public ulong MapId { get; }

    public ulong FallbackMap => MapId;

    public (int X, int Y, int Z) SpawnPos { get; }

    public uint Weather => _row.Weather;

    public uint GameTime { get; }

    private static uint ParseTod(string raw)
    {
        if (!TimeOnly.TryParseExact(raw, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ResourceException("S_PlayerIniTable.json", $"row 1 has a malformed Tod '{raw}'");
        return (uint)(time.Hour * 60 + time.Minute);
    }

    private static ulong? StorySpawnMap(MapAssets maps, TaskAssets tasks)
    {
        var step = tasks.FirstStep(TaskAssets.QuestMain, TaskAssets.OpeningTaskId);

        if (step == 0)
            return null;

        foreach (var action in tasks.Actions(TaskAssets.QuestMain, step))
        {
            var row = tasks.Action(TaskAssets.QuestMain, action);

            if (row is { MapId: > 0 } && maps.SoleMapOfWorld(row.MapId) is { } map)
                return map;
        }

        return null;
    }

    private static ItemGrant[] ParseItemColumn(string raw) =>
        raw.Split(separator: '|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(seg => {
                var parts = seg.Split(separator: '#', count: 2);
                var id = uint.Parse(parts[0].Trim());
                var count = parts.Length > 1 && uint.TryParse(parts[1].Trim(), out var c) ? c : 1u;
                return new ItemGrant(id, count);
            })
            .ToArray();
}
