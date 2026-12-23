using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class WantedGemAssets
{
    private readonly Dictionary<uint, PWPGem> _gems;
    private readonly Dictionary<uint, PWPGemPool[]> _pools;
    private readonly Dictionary<(uint Character, bool Main), PWPGemRecommend> _recommendations;

    public WantedGemAssets(IEnumerable<PWPGem> gems, IEnumerable<PWPGemPool> pools, IEnumerable<PWPGemRecommend> recommendations)
    {
        _gems = gems.ToDictionary(row => row.Id);
        _pools = pools.GroupBy(row => row.GroupId).ToDictionary(group => group.Key, group => group.ToArray());
        _recommendations = recommendations.ToDictionary(row => (row.Character, row.Type == 1));

        foreach (var row in _gems.Values)
        {
            if (!Enum.IsDefined(row.ModeType) || row.GemLevelDefault == 0 || row.GemLevelDefault > row.GemLevelMax
                || !Enum.IsDefined(row.TeamLimitType) || row.GemSource.Any(id => !_gems.ContainsKey(id))
                || row.ModeType == WantedGemForm.Reshaped && row.GemSource.Count != 1
                || row.ModeType == WantedGemForm.Reformed && (row.GemSource.Count != 2 || row.GemSource.Distinct().Count() != 2))
                throw new ResourceException("P_WPGem.json", $"Invalid Catalyst {row.Id}.");
        }

        if (_pools.Values.SelectMany(rows => rows).Any(row => !_gems.ContainsKey(row.GemId)))
            throw new ResourceException("P_WPGemPool.json", "Unknown Catalyst in pool.");
    }

    public PWPGem? Get(uint id) => _gems.GetValueOrDefault(id);
    public IReadOnlyList<PWPGemPool> Pool(uint id) => _pools.GetValueOrDefault(id) ?? [];
    public IEnumerable<PWPGem> Recipes => _gems.Values.Where(row => row.ModeType != WantedGemForm.Base);
    public PWPGemRecommend? Recommendation(uint character, bool main) => _recommendations.GetValueOrDefault((character, main));

    public bool TeamAllows(PWPGem gem, IReadOnlyList<uint> characters) => gem.TeamLimitType switch {
        WantedGemTeamLimit.None => true,
        WantedGemTeamLimit.AnyMember => characters.Any(gem.TeamLimitParam.Contains),
        WantedGemTeamLimit.MainCharacter => characters.Count > 0 && gem.TeamLimitParam.Contains(characters[0]),
        _ => false
    };

    public CmdWantedGemChain Chain()
    {
        var result = new CmdWantedGemChain();

        foreach (var row in Recipes.OrderBy(row => row.Id))
            if (row.ModeType == WantedGemForm.Reshaped)
                result.EvolveEdges.Add(new CmdWantedGemEvolveEdge { SrcGemId = row.GemSource.Single(), TargetGemId = row.Id });
            else
                result.MergeEdges.Add(new CmdWantedGemMergeEdge { TargetGemId = row.Id, SourceGemIds = { row.GemSource.Order() } });
        return result;
    }
}
