using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>
/// Implement pieces of the Implement Overhaul dungeons. The client lists two set icons per payout, such as 72010013: the
/// third and fourth digits are the difficulty and the last two are the set number found in the piece IDs. That number is
/// not always the suit ID (14 and 16 are swapped), so pieces are matched by ID.
/// </summary>
public sealed class ImplementDropAssets
{
    private const int SetIconShowType = 30;

    private sealed record Payout(IReadOnlyList<SImplementDropTable> Results, IReadOnlyDictionary<uint, uint[]> PiecesByRarity);

    private readonly Dictionary<uint, Payout> _payouts = [];

    public ImplementDropAssets(
        IEnumerable<PDropTableSystem> system,
        IEnumerable<SImplementDropTable> results,
        IEnumerable<PSubEquipmentTable> equipment,
        ItemAssets items
    )
    {
        var resultsByDifficulty = results.ToLookup(row => row.Difficulty);
        var pieces = equipment.ToLookup(row => (row.EquipmentLevel, Set: row.Id / 10 % 100));

        foreach (var row in system)
        {
            var icons = row.RewardShow.Select(entry => uint.Parse(entry.Split('=')[0]))
                .Where(id => items.Get(id)?.ShowType == SetIconShowType).ToArray();
            if (icons.Length == 0) continue;

            var difficulty = icons[0] / 10_000 % 100;
            var possible = resultsByDifficulty[difficulty].ToArray();
            if (possible.Length == 0 || possible.Any(result => result.Weight == 0))
                throw new ResourceException("S_ImplementDropTable.json", $"No usable result for difficulty {difficulty} of payout {row.Id}.");

            var byRarity = icons.SelectMany(icon => pieces[(possible[0].EquipmentLevel, icon % 100)])
                .GroupBy(piece => (uint)items.Get(piece.Id)!.Rare)
                .ToDictionary(group => group.Key, group => group.Select(piece => piece.Id).ToArray());

            if (possible.Any(result => result.Pieces.Index().Any(entry => entry.Item > 0 && !byRarity.ContainsKey((uint)entry.Index + 1))))
                throw new ResourceException("S_ImplementDropTable.json", $"Payout {row.Id} has no piece for a listed rarity.");

            _payouts[row.Id] = new Payout(possible, byRarity);
        }
    }

    /// <summary>Picks one recorded result, then draws every piece evenly among both sets and all slots.</summary>
    public IReadOnlyList<ItemGrant> Roll(uint id, Random random)
    {
        if (!_payouts.TryGetValue(id, out var payout)) return [];

        var pick = random.NextInt64(payout.Results.Sum(result => (long)result.Weight));
        var result = payout.Results.First(row => (pick -= row.Weight) < 0);
        var drawn = new List<uint>();

        for (var rarity = result.Pieces.Count; rarity > 0; rarity--)
        for (var count = 0; count < result.Pieces[rarity - 1]; count++)
        {
            var pool = payout.PiecesByRarity[(uint)rarity];
            drawn.Add(pool[random.Next(pool.Length)]);
        }

        return drawn.CountBy(piece => piece).Select(entry => new ItemGrant(entry.Key, (uint)entry.Value)).ToArray();
    }
}
