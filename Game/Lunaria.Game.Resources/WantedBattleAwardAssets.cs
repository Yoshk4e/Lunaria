using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WantedBattleAwardAssets
{
    private readonly Dictionary<uint, WantedBattleAwardRow[]> _uninjured;
    private readonly Dictionary<uint, WantedBattleAwardRow[]> _zombie;

    public WantedBattleAwardAssets(
        IEnumerable<PWPAwardGroup> uninjured,
        IEnumerable<PWPZombieContent> zombie,
        IEnumerable<PWantedPosterNPC> npcs,
        WantedAssets wanted
    )
    {
        _uninjured = IndexTiers(uninjured, wanted, "P_WPAwardGroup.json");
        _zombie = IndexTiers(zombie, wanted, "P_WPZombieContent.json");

        foreach (var npc in npcs)
        {
            if ((WantedNpcType)npc.NpcType == WantedNpcType.UninjuredBattle && !_uninjured.ContainsKey(npc.ExtraParam2)
                || (WantedNpcType)npc.NpcType == WantedNpcType.ZombieBattle && !_zombie.ContainsKey(npc.ExtraParam2))
                throw new ResourceException("P_WantedPosterNPC.json", $"NPC {npc.Id} references missing battle award group {npc.ExtraParam2}.");
        }
    }

    public IReadOnlyList<WantedBattleAwardRow>? EarnedTiers(PWantedPosterNPC npc, uint hurtCount, uint defeatedEnemies)
    {
        return (WantedNpcType)npc.NpcType switch {
            WantedNpcType.UninjuredBattle => _uninjured[npc.ExtraParam2].Where(tier => hurtCount <= tier.Count).Reverse().ToArray(),
            WantedNpcType.ZombieBattle => _zombie[npc.ExtraParam2].Where(tier => defeatedEnemies >= tier.Count).ToArray(),
            _ => null
        };
    }

    private static Dictionary<uint, WantedBattleAwardRow[]> IndexTiers(
        IEnumerable<WantedBattleAwardRow> rows, WantedAssets wanted, string table)
    {
        var groups = rows.GroupBy(row => row.Group).ToDictionary(group => group.Key, group => group.OrderBy(row => row.Count).ToArray());

        foreach (var (group, tiers) in groups)
        {
            if (group == 0 || tiers.Select(tier => tier.Count).Distinct().Count() != tiers.Length
                           || tiers.Any(tier => tier.Award.Any(id => wanted.Award(id) is null)))
                throw new ResourceException(table, $"Invalid battle award group {group}.");
        }

        return groups;
    }
}
