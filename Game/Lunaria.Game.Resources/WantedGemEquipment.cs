using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record WantedGemMember(uint Slot, uint CharacterId, IReadOnlyList<uint> Gems);

public sealed class WantedGemEquipment(WantedGemAssets assets, IReadOnlyList<uint> limits)
{
    private sealed record GemPosition(uint Member, int Index, uint Id);

    public bool Valid(IReadOnlyList<WantedGemMember> members, IReadOnlySet<uint> inventory)
    {
        var equipped = members.SelectMany(member => member.Gems).Where(id => id != 0).ToArray();

        return members.All(member => member.Slot > 0 && member.Slot <= limits.Count
                                                     && member.Gems.Count <= limits[(int)member.Slot - 1])
               && equipped.Distinct().Count() == equipped.Length && equipped.All(inventory.Contains);
    }

    public IReadOnlyList<WantedGemMember> Equip(IReadOnlyList<WantedGemMember> members, IReadOnlySet<uint> inventory, bool manual)
    {
        var slots = members.ToDictionary(member => member.Slot, member => member.Gems
            .Concat(Enumerable.Repeat(0U, (int)limits[(int)member.Slot - 1])).Take((int)limits[(int)member.Slot - 1]).ToArray());

        var removed = slots.SelectMany(pair => pair.Value.Select((id, index) => new GemPosition(pair.Key, index, id)))
            .Where(slot => slot.Id != 0 && !inventory.Contains(slot.Id)).ToArray();
        foreach (var slot in removed) slots[slot.Member][slot.Index] = 0;

        var sorted = members.OrderBy(member => member.Slot == 1 ? 0 : 1)
            .ThenBy(member => assets.Recommendation(member.CharacterId, member.Slot == 1)?.Priority ?? uint.MaxValue)
            .ThenBy(member => member.Slot).ToArray();
        var pending = new Queue<uint>(inventory.Order().Where(id => !slots.Values.Any(values => values.Contains(id))));
        var seen = new HashSet<uint>();

        while (pending.TryDequeue(out var id))
        {
            if (!seen.Add(id)) continue;

            var gem = assets.Get(id)!;

            var prior = removed.Where(slot => gem.GemSource.Contains(slot.Id)).OrderBy(slot => slot.Member)
                .ThenByDescending(slot => slot.Index).FirstOrDefault();

            if (manual)
            {
                if (prior is not null && slots[prior.Member][prior.Index] == 0) slots[prior.Member][prior.Index] = id;
                continue;
            }
            var displaced = Place(sorted, slots, id);
            if (displaced != 0) pending.Enqueue(displaced);
        }
        return members.Select(member => member with { Gems = slots[member.Slot] }).ToArray();
    }

    private uint Place(IReadOnlyList<WantedGemMember> members, Dictionary<uint, uint[]> slots, uint id)
    {
        foreach (var member in members)
        {
            var recommendation = assets.Recommendation(member.CharacterId, member.Slot == 1);
            if (recommendation is null) continue;

            var displaced = PlaceRecommended(slots[member.Slot], id, recommendation, explicitRank: true)
                            ?? PlaceRecommended(slots[member.Slot], id, recommendation, explicitRank: false);
            if (displaced is not null) return displaced.Value;
        }

        foreach (var member in members)
        {
            var index = Array.IndexOf(slots[member.Slot], 0U);
            if (index < 0) continue;

            slots[member.Slot][index] = id;
            return 0;
        }
        return 0;
    }

    private uint? PlaceRecommended(uint[] positions, uint id, PWPGemRecommend recommendation, bool explicitRank)
    {
        if (explicitRank ? !recommendation.RecommendGem.Contains(id) : TagScore(id, recommendation).Length == 0)
            return null;

        var index = Array.IndexOf(positions, 0U);

        if (index < 0)
        {
            index = WorstSlot(positions, recommendation, explicitRank);
            if (index < 0 || Compare(id, positions[index], recommendation, explicitRank) <= 0) return null;
        }
        var previous = positions[index];
        positions[index] = id;
        return previous;
    }

    private int WorstSlot(uint[] slots, PWPGemRecommend recommendation, bool explicitRank)
    {
        var worst = -1;

        for (var index = 0; index < slots.Length; index++)
            if (worst < 0 || Compare(slots[index], slots[worst], recommendation, explicitRank) < 0)
                worst = index;
        return worst;
    }

    private int Compare(uint left, uint right, PWPGemRecommend recommendation, bool explicitRank)
    {
        if (explicitRank)
        {
            var leftRank = recommendation.RecommendGem.IndexOf(left);
            var rightRank = recommendation.RecommendGem.IndexOf(right);
            return (rightRank < 0 ? int.MaxValue : rightRank).CompareTo(leftRank < 0 ? int.MaxValue : leftRank);
        }
        var first = TagScore(left, recommendation);
        var second = TagScore(right, recommendation);
        if (first.Length != second.Length) return first.Length.CompareTo(second.Length);

        for (var index = 0; index < first.Length; index++)
            if (first[index] != second[index])
                return second[index].CompareTo(first[index]);

        return 0;
    }

    private int[] TagScore(uint id, PWPGemRecommend recommendation) => recommendation.RecommendTag
        .Select((tag, index) => (tag, index)).Where(pair => assets.Get(id)!.GemTag.Contains(pair.tag))
        .Select(pair => pair.index).ToArray();
}
