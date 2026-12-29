using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class LockPickingAssets
{
    private readonly Dictionary<uint, PLockInstanceTable> _instances;
    private readonly Dictionary<LockDifficulty, IReadOnlyList<ItemGrant>> _rewards;
    private readonly uint _supplementalPoints;
    public PLockPinTable InitialPin { get; }
    public IReadOnlyList<PLockPickingLevelTable> Levels { get; }

    internal LockPickingAssets(GameData data)
    {
        InitialPin = data.PLockPinTable.Values.Single(row => row.Quality == LockPinQuality.Common);
        Levels = data.PLockPickingLevelTable.Values.OrderBy(row => row.Id).ToArray();
        if (data.Policy.FundFullLockPickingTree)
        {
            var nativePoints = Levels.Sum(row => (long)row.TalentPointReward);
            _supplementalPoints = checked((uint)Math.Max(0, data.WorldSkills.TotalPointCost(WorldSkillTreeKind.LockPicking) - nativePoints));
        }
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
    public uint SupplementalPoints(uint experience)
    {
        var maximum = Levels[^1].ExpRequired;
        if (_supplementalPoints == 0 || maximum == 0) return 0;

        // Extra points accrue between native level rewards.
        return (uint)((ulong)Math.Min(experience, maximum) * _supplementalPoints / maximum);
    }

    public IReadOnlyList<ItemGrant> Rewards(LockDifficulty difficulty) => _rewards.GetValueOrDefault(difficulty) ?? [];
}
