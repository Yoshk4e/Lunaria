using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class MultiRewardAssets
{
    private readonly Dictionary<uint, PMultiRewardActivityTable> _activities;
    public IReadOnlyCollection<PMultiRewardActivityTable> Activities => _activities.Values;

    internal MultiRewardAssets(GameData data)
    {
        _activities = data.PMultiRewardActivityTable.Values.ToDictionary(row => row.Id);

        if (_activities.Values.Any(row => !Enum.IsDefined(row.Type) || !Enum.IsDefined(row.CountType) || row.Count == 0 || row.Factor == 0))
            throw new ResourceException("Multi-reward activities", "Invalid native reward quota");
    }

    public PMultiRewardActivityTable? Activity(uint id) => _activities.GetValueOrDefault(id);
}
