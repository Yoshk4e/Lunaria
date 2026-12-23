using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class BattlePassAssets
{
    private readonly Dictionary<(uint Pass, uint Level), PBattlePassLevel> _levels = [];
    private readonly Dictionary<uint, uint> _maxLevels = [];
    private readonly Dictionary<uint, PBattlePass> _passes = [];
    private readonly Dictionary<uint, ActivityWindow> _windows = [];
    private readonly Dictionary<uint, uint> _experienceItems = [];
    private readonly Dictionary<(uint Pass, uint Level), IReadOnlyList<ItemGrant>> _rewards = [];

    private enum PassTimeZone
    {
        Server,
        UtcPlusEight
    }

    public BattlePassAssets(
        IReadOnlyDictionary<string, PBattlePass> passes,
        IReadOnlyDictionary<string, PBattlePassLevel> levels,
        ItemAssets items
    )
    {
        foreach (var row in passes.Values)
        {
            if (row.Id == 0 || !_passes.TryAdd(row.Id, row))
                throw new ResourceException("P_BattlePass.json", $"invalid or duplicate battle pass ID {row.Id}");

            if (items.Get(row.BpExpItem)?.Param is not [var target] || target != row.Id
                                                                    || items.BattlePassOf(row.BpExpItem) != row.Id ||
                                                                    !_experienceItems.TryAdd(row.BpExpItem, row.Id))
                throw new ResourceException("P_BattlePass.json", $"battle pass {row.Id} has an invalid XP item mapping");

            var start = Boundary(row.StartTime, row.StartTimeType);
            var end = Boundary(row.EndTime, row.EndTimeType)?.AddSeconds(1);

            if (start is not null && end is not null && start >= end)
                throw new ResourceException("P_BattlePass.json", $"battle pass {row.Id} has an empty availability window");

            _windows[row.Id] = new(start, end);
        }

        foreach (var row in levels.Values)
        {
            if (!_passes.ContainsKey(row.Bp) || row.Level == 0 || !_levels.TryAdd((row.Bp, row.Level), row))
                throw new ResourceException("P_BattlePassLevel.json", $"invalid or duplicate level {row.Level} for battle pass {row.Bp}");

            _maxLevels[row.Bp] = Math.Max(_maxLevels.GetValueOrDefault(row.Bp), row.Level);
            var rewards = RewardStrings.Parse(row.Id, row.Award);

            if (rewards.Any(reward => !items.Exists(reward.ItemId)))
                throw new ResourceException("P_BattlePassLevel.json", $"battle pass reward {row.Id} contains an unknown item");

            _rewards[(row.Bp, row.Level)] = rewards;
        }

        if (_passes.Count is 0 or > (int)EnmSizeLimit.MaxBattlePassLen)
            throw new ResourceException("P_BattlePass.json", "battle pass count is outside protocol limits");

        foreach (var pass in _passes.Keys)
        {
            if (!_maxLevels.TryGetValue(pass, out var maximum) || maximum != _levels.Values.Count(row => row.Bp == pass))
                throw new ResourceException("P_BattlePassLevel.json", $"battle pass {pass} does not have contiguous levels starting at 1");
        }
    }

    public bool Exists(uint id) => _passes.ContainsKey(id);

    public bool ActiveAt(uint id, DateTimeOffset now)
    {
        return _windows.TryGetValue(id, out var window) && window.Contains(now);
    }

    private static DateTimeOffset? Boundary(string text, uint type)
    {
        var offset = (PassTimeZone)type switch {
            PassTimeZone.Server => TimeSpan.FromSeconds(GameDay.TimeZoneOffsetSeconds),
            PassTimeZone.UtcPlusEight => TimeSpan.FromHours(8),
            _ => throw new ResourceException("P_BattlePass.json", $"unknown availability timezone type {type}")
        };
        if (text.Length == 0) return null;

        if (!DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new ResourceException("P_BattlePass.json", $"invalid availability timestamp {text}");

        return new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), offset).ToUniversalTime();
    }

    public uint ExpItem(uint id) => _passes.GetValueOrDefault(id)?.BpExpItem ?? 0;
    public uint? PassForItem(uint id) => _experienceItems.TryGetValue(id, out var pass) ? pass : null;
    public uint MaxLevel(uint id) => _maxLevels.GetValueOrDefault(id);
    public uint ExpNeed(uint id, uint level) => _levels.GetValueOrDefault((id, level))?.ExpNeed ?? 0;

    public IReadOnlyList<ItemGrant> Award(uint id, uint level)
    {
        return _rewards.TryGetValue((id, level), out var rewards) ?
            rewards :
            throw new ResourceException("P_BattlePassLevel.json", $"missing reward for battle pass {id} level {level}");
    }
}
