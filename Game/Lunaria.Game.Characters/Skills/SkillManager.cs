using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Characters;

public sealed partial class SkillManager(GameData assets) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Characters.Skills");

    private readonly TrackedSortedDictionary<uint, uint> __tracked_groups = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, uint> _groups { get; }
    private readonly TrackedSortedDictionary<ulong, TalentState> __tracked_talents = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, TalentState> _talents { get; }

    public bool GrantStarter(CharacterManager characters)
    {
        var added = false;

        foreach (var character in characters.All)
        {
            if (_talents.TryAdd(character.InstId, new TalentState()))
                added = true;

            foreach (var (group, level) in assets.Characters.StartingSkillGroups(character.CharacterId))
            {
                if (_groups.TryAdd(group, level))
                    added = true;
            }
        }

        return added;
    }

    public void ReconcileRoster(CharacterManager characters)
    {
        var owned = characters.All.SelectMany(character => assets.Characters.StartingSkillGroups(character.CharacterId))
            .Select(group => group.Group).ToHashSet();
        foreach (var group in _groups.Keys.Where(group => !owned.Contains(group)).ToArray())
            _groups.Remove(group);
        GrantStarter(characters);
    }

    public void Load(
        IEnumerable<(uint Group, uint Level)> groups,
        IEnumerable<(ulong InstId, TalentState State)> talents,
        CharacterManager characters
    )
    {
        _groups.Clear();
        var ownedGroups = characters.All.SelectMany(character => assets.Characters.StartingSkillGroups(character.CharacterId))
            .Select(pair => pair.Group).ToHashSet();

        foreach (var (group, level) in groups)
        {
            if (ownedGroups.Contains(group) && assets.Skills.GroupExists(group))
                _groups[group] = Math.Clamp(level, assets.Skills.InitLevel(group), assets.Skills.MaxLevel(group));
        }

        _talents.Clear();

        foreach (var (instId, state) in talents)
        {
            if (characters.Owns(instId))
                _talents[instId] = state;
        }

        AcceptLoadedState();
    }

    public IReadOnlyList<(uint Group, uint Level)> SkillGroups() =>
        _groups.Select(kv => (kv.Key, kv.Value)).ToList();

    public IReadOnlyList<(ulong InstId, TalentState State)> Talents() =>
        _talents.Select(kv => (kv.Key, kv.Value)).ToList();

    public IReadOnlyList<TalentInfo> TalentInfos() =>
        _talents.Select(kv => new TalentInfo {
            InstId = kv.Key,
            Nodes = { kv.Value.Nodes.Values.Select(node => node.ToProto()) }
        }).ToList();
}
