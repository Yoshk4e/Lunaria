using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HouseResidents(uint House, IReadOnlyList<ulong> Characters, ulong Housekeeper);
public sealed record ButlerExperience(ulong Character, ulong Amount);

public sealed record ButlerTimer(
    uint House,
    uint Group,
    long Started,
    long LastTick,
    IReadOnlyList<ItemGrant> Items,
    IReadOnlyList<ButlerExperience> Experience
)
{
    public long ProducedSeconds { get; init; }
}

public sealed record ButlerUsage(uint Group, long Week, uint Count);

public sealed record ButlerProductionState
{
    public IReadOnlyList<HouseResidents> Residents { get; init; } = [];
    public IReadOnlyList<ButlerTimer> Timers { get; init; } = [];
    public IReadOnlyList<ButlerUsage> Usage { get; init; } = [];
}

public sealed partial class ButlerManager
{
    private ButlerProductionState __tracked_production = new();
    [Tracked] private partial ButlerProductionState _production { get; set; }
    public ButlerProductionState Production => _production;
    [Untracked] public Func<uint, DateTimeOffset, uint> WeeklySpent { get; set; } = (_, _) => 0;
    public HouseResidents Residents(uint house) => _production.Residents.FirstOrDefault(row => row.House == house) ?? new(house, [], 0);
    public bool Active(uint house) => Residents(house).Housekeeper != 0;

    public IEnumerable<PHouseInteriorButlerSkillTable> Effects(Func<uint, bool> owned) => assets.Groups
        .Select(group => assets.Skill(group, Level(group, id => owned(id) && Active(id))))
        .OfType<PHouseInteriorButlerSkillTable>();

    public uint Scalar(ButlerSkillEffect type, Func<uint, bool> owned) => Effects(owned)
        .Where(row => row.SkillEffectType == type).Select(ButlerAssets.ScalarValue).DefaultIfEmpty().Max();

    public IEnumerable<AttributeModifier> Modifiers(Func<uint, bool> owned) => Effects(owned)
        .Where(row => row.SkillEffectType == ButlerSkillEffect.AddAttribute).Select(row => assets.Modifier(row.Id));

    public void SetResidents(uint house, IReadOnlyList<ulong> characters, ulong butler) => _production = _production with {
        Residents = _production.Residents.Where(row => row.House != house).Append(new(house, characters.ToArray(), butler))
            .OrderBy(row => row.House).ToArray()
    };

    public static long Week(DateTimeOffset now)
    {
        var day = GameDay.Start(now);
        return day.AddDays(-((7 + (int)day.DayOfWeek - (int)DayOfWeek.Monday) % 7)).ToUnixTimeSeconds();
    }

    public uint Used(uint group, DateTimeOffset now) =>
        _production.Usage.FirstOrDefault(row => row.Group == group && row.Week == Week(now))?.Count ?? 0;

    public uint Remaining(PHouseInteriorButlerSkillTable row, DateTimeOffset now)
    {
        var rule = ButlerAssets.DungeonRule(row);
        var total = rule.Count;

        var used = row.SkillEffectType == ButlerSkillEffect.WeeklyDungeon ?
            WeeklySpent(rule.DungeonTypes.Single(), now) :
            Used(row.SkillGroup, now);
        return total - Math.Min(total, used);
    }

    public void Consume(uint group, uint count, DateTimeOffset now) => _production = _production with {
        Usage = _production.Usage.Where(row => row.Group != group).Append(new(group, Week(now), checked(Used(group, now) + count))).ToArray()
    };

    public void LoadProduction(ButlerProductionState state, Func<ulong, uint?> character, Func<uint, bool> itemExists)
    {
        if (state.Residents.Count > (int)EnmSizeLimit.MaxHouseInteriorButlerHouseNum
            || state.Residents.Select(row => row.House).Distinct().Count() != state.Residents.Count
            || state.Residents.Any(row => assets.Interior(row.House) is not {} rule || row.Characters.Count > rule.ResidentCount
                                                                                    || row.Characters.Distinct().Count() !=
                                                                                    row.Characters.Count ||
                                                                                    row.Characters.Any(uid => character(uid) is null)
                                                                                    || row.Housekeeper != 0 &&
                                                                                    !row.Characters.Contains(row.Housekeeper))
            || state.Residents.SelectMany(row => row.Characters).Distinct().Count() != state.Residents.Sum(row => row.Characters.Count))
            throw new InvalidDataException("Invalid saved house residents");

        ValidateTimers(state.Timers, character, itemExists);

        if (state.Usage.Select(row => row.Group).Distinct().Count() != state.Usage.Count
            || state.Usage.Any(row => !assets.Supports(row.Group) || row.Week < 0))
            throw new InvalidDataException("Invalid saved butler weekly usage");

        _production = state;
        AcceptLoadedState();
    }

    private void ValidateTimers(IReadOnlyList<ButlerTimer> timers, Func<ulong, uint?> character, Func<uint, bool> itemExists)
    {
        if (timers.Select(row => (row.House, row.Group)).Distinct().Count() != timers.Count
            || timers.GroupBy(row => row.House).Any(group => group.Count() > (int)EnmSizeLimit.MaxHouseButlerTimerNum))
            throw new InvalidDataException("Invalid saved butler timer count");

        foreach (var timer in timers)
        {
            var rule = assets.Skill(timer.Group, Math.Max(1, _levels.GetValueOrDefault(timer.Group)));

            if (rule is null || !Periodic(rule.SkillEffectType) || assets.HouseCap(timer.House, timer.Group) == 0
                || timer.Started < 0 || timer.LastTick < timer.Started || timer.ProducedSeconds < 0 ||
                timer.ProducedSeconds > ButlerAssets.Periodic(rule).StorageSeconds
                || timer.Items.Count > (int)EnmSizeLimit.MaxHouseButlerPendingItemNum
                || timer.Items.Any(item => item.Count == 0 || !itemExists(item.ItemId))
                || timer.Items.Select(item => item.ItemId).Distinct().Count() != timer.Items.Count
                || timer.Experience.Select(exp => exp.Character).Distinct().Count() != timer.Experience.Count
                || timer.Experience.Any(exp => exp.Amount == 0 || character(exp.Character) is null)
                || rule.SkillEffectType == ButlerSkillEffect.GainItem && timer.Experience.Count != 0
                || rule.SkillEffectType != ButlerSkillEffect.GainItem && timer.Items.Count != 0)
                throw new InvalidDataException($"Invalid saved butler timer {timer.House}/{timer.Group}");
        }
    }
}
