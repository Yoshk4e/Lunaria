using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class CoffeeAssets
{
    private readonly Dictionary<uint, PCoffeeStage> _stages;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _replay;
    private readonly Dictionary<uint, IReadOnlyDictionary<CoffeeStar, IReadOnlyList<ItemGrant>>> _stars;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _scoreCounts;
    public IReadOnlyCollection<PCoffeeStage> Stages => _stages.Values;
    public IReadOnlyList<PCoffeeIngre> Ingredients { get; }
    public IReadOnlyList<PCoffeeAddIns> AddIns { get; }

    internal CoffeeAssets(GameData data)
    {
        _stages = data.PCoffeeStage.Values.ToDictionary(row => row.Id);
        Ingredients = data.PCoffeeIngre.Values.OrderBy(row => row.Id).ToArray();
        AddIns = data.PCoffeeAddIns.Values.OrderBy(row => row.Id).ToArray();
        _replay = _stages.Values.ToDictionary(row => row.Id, row => RewardStrings.Parse(row.Id, row.ReplayReward));

        _stars = _stages.Values.ToDictionary(row => row.Id, row =>
            (IReadOnlyDictionary<CoffeeStar, IReadOnlyList<ItemGrant>>)new Dictionary<CoffeeStar, IReadOnlyList<ItemGrant>> {
                [CoffeeStar.Score] = RewardStrings.Parse(row.Id, row.RankRewardS),
                [CoffeeStar.Time] = RewardStrings.Parse(row.Id, row.RankRewardA),
                [CoffeeStar.Combo] = RewardStrings.Parse(row.Id, row.RankRewardB)
            });
        _scoreCounts = _stages.Values.ToDictionary(row => row.Id, row => RewardStrings.Parse(row.Id, row.ScoreRewardNum));

        if (_stages.Values.Any(row => !Enum.IsDefined(row.CoffeeGameMode) || _replay[row.Id].Count == 0)
            || _replay.Values.Concat(_stars.Values.SelectMany(stars => stars.Values)).SelectMany(items => items)
                .Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("Coffee", "Invalid stages or reward items");
    }

    public PCoffeeStage? Stage(uint id) => _stages.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant> Rank(uint id, IEnumerable<CoffeeStar> stars) => stars.SelectMany(star => _stars[id][star]).ToArray();

    public IReadOnlyList<ItemGrant> Replay(uint id, uint times) =>
        _replay[id].Select(item => item with { Count = checked(item.Count * times) }).ToArray();

    public uint ReplayCount(uint id, uint score, int stars) => _stages[id].CoffeeGameMode == CoffeeGameMode.Normal ?
        stars > 0 ? 1u : 0u :
        _scoreCounts[id].Where(row => row.ItemId <= score).Select(row => row.Count).DefaultIfEmpty().Max();
}
