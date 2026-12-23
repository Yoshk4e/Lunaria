using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed partial class BalatroAssets
{
    private readonly Dictionary<uint, PBalatroPVELevelTable> _levels;
    private readonly Dictionary<(uint Field, uint Round), PBalatroPVEFieldTable> _rounds;
    private readonly Dictionary<uint, PBalatroPlayerTable> _players;
    private readonly Dictionary<uint, PBalatroJokersTable> _jokers;
    private readonly Dictionary<uint, BalatroConsumableRow> _planets;
    private readonly Dictionary<uint, BalatroConsumableRow> _tarots;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _firstRewards;
    private readonly Dictionary<uint, uint> _jokerUnlockItems;
    public uint InitialGold { get; }
    public uint RefreshCost { get; }
    public uint RefreshCostAdd { get; }
    public uint MaxJokerSlots { get; }
    public uint MaxConsumableSlots { get; }
    public uint NegativeSlots { get; }
    public uint MaxNegative { get; }
    public uint MaxGoldGain { get; }
    public uint ReplayRiskCost { get; }
    public uint BattlePassId { get; }
    public IReadOnlyList<ItemGrant> ReplayRewards { get; }

    internal BalatroAssets(GameData data)
    {
        var constants = data.PBalatroConst.Values.ToDictionary(row => row.Key, row => row.Value);
        uint Value(BalatroConstant key) => uint.Parse(constants[key], CultureInfo.InvariantCulture);
        InitialGold = Value(BalatroConstant.InitialMoney);
        RefreshCost = Value(BalatroConstant.ShopRefreshCost);
        RefreshCostAdd = Value(BalatroConstant.ShopRefreshCostAdd);
        MaxJokerSlots = Value(BalatroConstant.MaxJokerSlots);
        MaxConsumableSlots = Value(BalatroConstant.MaxConsumableSlots);
        NegativeSlots = Value(BalatroConstant.NegativeSlot);
        MaxNegative = Value(BalatroConstant.MaxNegative);
        MaxGoldGain = Value(BalatroConstant.AddGoldMax);
        ReplayRiskCost = Value(BalatroConstant.RepeatedStaminaCost);
        BattlePassId = Value(BalatroConstant.BattlePassId);
        ReplayRewards = RewardStrings.ParseItems(0, constants[BalatroConstant.RepeatedDropID].Split('#'), data.Items);
        _levels = data.PBalatroPVELevelTable.Values.ToDictionary(row => row.Id);
        _rounds = data.PBalatroPVEFieldTable.Values.ToDictionary(row => (row.FieldId, row.RoundIndex));
        _players = data.PBalatroPlayerTable.Values.ToDictionary(row => row.Id);
        _jokers = data.PBalatroJokersTable.Values.ToDictionary(row => row.Id);

        _jokerUnlockItems = data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.UnlockBalatroJoker)
            .ToDictionary(row => row.Param.Single(), row => row.Id);
        _planets = data.PBalatroPlanetsTable.Values.ToDictionary(row => row.Id, row => (BalatroConsumableRow)row);
        _tarots = data.PBalatroTarotsTable.Values.ToDictionary(row => row.Id, row => (BalatroConsumableRow)row);
        _firstRewards = _levels.Values.ToDictionary(row => row.Id, row => RewardStrings.ParseItems(row.Id, row.Reward, data.Items));
        InitializeShops(data);

        if (_levels.Count > (int)EnmSizeLimit.MaxBalatroLevelLen || _players.Count > (int)EnmSizeLimit.MaxBalatroCharacterLen
                                                                 || _levels.Values.Any(row => !_players.ContainsKey(row.CharacterId) ||
                                                                                              Round(row.Id, 1) is null
                                                                                              || row.UnlockId != 0 &&
                                                                                              !_levels.ContainsKey(row.UnlockId)
                                                                                              || row.HellStartRoundIndex != 0 && Round(row.Id,
                                                                                                  row.HellStartRoundIndex) is null)
                                                                 || _jokerUnlockItems.Keys.Any(id => !_jokers.ContainsKey(id))
                                                                 || _jokers.Values.Any(row =>
                                                                     row.BuyPrice.Count != Enum.GetValues<BalatroEdition>().Length ||
                                                                     row.SellPrice.Count != row.BuyPrice.Count))
            throw new ResourceException("Scarlet Gambit", "Invalid native levels, rounds or card prices");
    }

    public PBalatroPVELevelTable? Level(uint id) => _levels.GetValueOrDefault(id);

    public PBalatroPVEFieldTable? Round(uint level, uint round) =>
        _levels.TryGetValue(level, out var row) ? _rounds.GetValueOrDefault((row.FieldId, round)) : null;

    public PBalatroPlayerTable? Character(uint id) => _players.GetValueOrDefault(id);

    public IReadOnlyList<uint> UnlockedCharacters(uint intel, IReadOnlyCollection<uint> passed) => _players.Values
        .Where(row => row.IsOpen && intel >= row.IntelCenterLevel && (row.LevelDiff == 0 || passed.Contains(row.LevelDiff)))
        .Select(row => row.Id).Order().ToArray();

    public IReadOnlyList<ItemGrant> FirstRewards(uint level) => _firstRewards[level];

    public uint JokerSlots(uint level)
    {
        var player = _players[_levels[level].CharacterId];

        return player.Effect == BalatroPlayerEffect.Argos ?
            checked(MaxJokerSlots - uint.Parse(player.EffectParam[1], CultureInfo.InvariantCulture)) :
            MaxJokerSlots;
    }

    public uint WraithJoker(Random random)
    {
        var choices = _jokers.Values.Where(row => row.Quality >= BalatroJokerQuality.Uncommon).ToArray();
        return choices[random.Next(choices.Length)].Id;
    }

    public bool HasRoundId(uint id) => _rounds.Values.Any(row => row.Id == id);
    public bool JokerUnlocked(uint id, Func<uint, bool> hasItem) => !_jokerUnlockItems.TryGetValue(id, out var item) || hasItem(item);
}
