using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class LockPickingAssets
{
    private readonly Dictionary<uint, PLockInstanceTable> _instances;
    private readonly Dictionary<LockDifficulty, IReadOnlyList<ItemGrant>> _rewards;
    public PLockPinTable InitialPin { get; }
    public IReadOnlyList<PLockPickingLevelTable> Levels { get; }

    internal LockPickingAssets(GameData data)
    {
        InitialPin = data.PLockPinTable.Values.Single(row => row.Quality == LockPinQuality.Common);
        Levels = data.PLockPickingLevelTable.Values.OrderBy(row => row.Id).ToArray();
        _instances = data.PLockInstanceTable.Values.ToDictionary(row => row.Id);

        _rewards = data.PLockDifficultyTable.Values.ToDictionary(row => row.Difficulty, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(
            row.Id,
            row.Reward.SelectMany(value => value.Split('#')).Select(value => value.Replace(':', '='))));

        if (InitialPin.MaxDurability == 0 || InitialPin.MaxCount == 0 || InitialPin.RecoverInterval == 0
            || Levels.Count == 0 || Levels[0].Id != 1 || Levels[0].ExpRequired != 0
            || Levels.Where((row, index) => row.Id != index + 1 || index > 0 && row.ExpRequired <= Levels[index - 1].ExpRequired).Any()
            || _instances.Values.Any(row => !Enum.IsDefined(row.Difficulty))
            || _rewards.Values.SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("Lockpicking catalogs", "Invalid initial pins, XP ladder, locks or rewards");
    }

    public PLockInstanceTable? Instance(uint id) => _instances.GetValueOrDefault(id);
    public PLockPickingLevelTable Level(uint experience) => Levels.Last(row => row.ExpRequired <= experience);
    public IReadOnlyList<ItemGrant> Rewards(LockDifficulty difficulty) => _rewards.GetValueOrDefault(difficulty) ?? [];
}
