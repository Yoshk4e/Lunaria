using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum AffinityReadKind
{
    Intel,
    Voice,
    Photo
}

public sealed record AffinityScenarioPool(IReadOnlyList<uint> First, IReadOnlyList<uint> Repeat);

public sealed partial class AffinityAssets
{
    private Dictionary<(uint Character, uint Location), AffinityScenarioPool> _scenarios = [];
    private Dictionary<uint, PAffinityInteractionReward> _dates = [];
    private Dictionary<uint, uint> _characterTasks = [];
    private Dictionary<uint, IReadOnlyList<ItemGrant>> _dateRewards = [];
    public LetterAssets Letters { get; private set; } = null!;
    public IReadOnlyCollection<PAffinityInteractionReward> Dates => _dates.Values;

    private void LoadSocial(GameData data)
    {
        Letters = new(data);
        _dates = data.PAffinityInteractionReward.Values.Where(row => row.DateTaskId.Count > 0).ToDictionary(row => row.Id);
        _dateRewards = _dates.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id, row.DateReward));
        _characterTasks = data.PAffinityCharacterTask.Values.ToDictionary(row => row.Id, row => row.TaskId);

        foreach (var location in data.CAffinityInviteLocation.Values)
        {
            var first = ParseScenarios(location.FirstTimeScenarioIds);
            var repeat = ParseScenarios(location.ScenarioIds);

            foreach (var character in first.Keys.Concat(repeat.Keys).Distinct())
                _scenarios[(character, location.Id)] =
                    new(first.GetValueOrDefault(character) ?? [], repeat.GetValueOrDefault(character) ?? []);
        }

        if (_dateRewards.Values.SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("P_AffinityInteractionReward.json", "invalid date payout items");
    }

    private static Dictionary<uint, IReadOnlyList<uint>> ParseScenarios(string text) => text.Split('#', StringSplitOptions.RemoveEmptyEntries)
        .Select(segment => segment.Split('='))
        .ToDictionary(parts => uint.Parse(parts[0], CultureInfo.InvariantCulture), parts => (IReadOnlyList<uint>)parts.Skip(1)
            .SelectMany(value => value.Split(',')).Select(value => uint.Parse(value, CultureInfo.InvariantCulture)).ToArray());

    public AffinityScenarioPool? Scenarios(uint character, uint location) => _scenarios.GetValueOrDefault((character, location));

    public bool LocationUnlocked(uint character, uint level, uint location) => _levels.Values
        .Any(row => row.CharacterId == character && row.Level <= level && row.UnlockLocationId.Contains(location));

    public PAffinityInteractionReward? Date(uint id) => _dates.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant> DateRewards(uint id) => _dateRewards[id];

    public bool DateUnlocked(uint character, uint level, uint id) => _levels.Values
        .Any(row => row.CharacterId == character && row.Level <= level && row.UnlockAppointment.Contains(id));

    public bool IsDateTask(uint task) => _dates.Values.Any(row => row.DateTaskId.Contains(task)
                                                                  || row.SubDateTaskId.SelectMany(value => value.Split('=')).Any(value =>
                                                                      uint.Parse(value, CultureInfo.InvariantCulture) == task));

    public uint CharacterTask(uint character) => _characterTasks.GetValueOrDefault(character);

    public IReadOnlyList<uint> Readable(uint character, uint level, AffinityReadKind kind) => _levels.Values
        .Where(row => row.CharacterId == character && row.Level <= level)
        .SelectMany(row => kind == AffinityReadKind.Intel ? row.UnlockIntel : row.UnlockVoices).Distinct().Order().ToArray();
}
