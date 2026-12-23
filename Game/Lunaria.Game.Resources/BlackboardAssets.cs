using System.Text;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class BlackboardAssets
{
    private readonly Dictionary<uint, PAffixBlackboard[]> _groups;
    private readonly Dictionary<uint, PAffixBlackboard> _rows;
    private readonly Dictionary<uint, uint> _posters;

    internal BlackboardAssets(GameData assets)
    {
        _groups = assets.PAffixBlackboard.Values.GroupBy(row => row.GroupId)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());
        _rows = assets.PAffixBlackboard.Values.ToDictionary(row => row.Id);

        _posters = assets.PWantedPosterTable.Values.Where(row => row.BlackboardGroupId != 0)
            .ToDictionary(row => row.BlackboardGroupId, row => row.Id);

        if (_groups.Count > (int)EnmSizeLimit.MaxBlackboardGroupNum || _groups.Any(group => group.Key == 0
                                                                                            || group.Value.Length >
                                                                                            (int)EnmSizeLimit.MaxBlackboardKeysPerGroup
                                                                                            || group.Value.Select(row => row.Key)
                                                                                                .Distinct(StringComparer.Ordinal).Count() !=
                                                                                            group.Value.Length)
                                                                    || _rows.Values.Any(row => !Enum.IsDefined(row.Type) ||
                                                                        !float.IsFinite(row.InitValue)
                                                                        || row.Key.Length == 0 || row.Key.Contains('\0') ||
                                                                        Encoding.UTF8.GetByteCount(row.Key) >=
                                                                        (int)EnmSizeLimit.MaxBlackboardKeyLen
                                                                        || (row.Type is BlackboardType.WPGemTagCnt
                                                                            or BlackboardType.WPBlessLeagueCnt ?
                                                                            row.Params.Count != 1 :
                                                                            row.Params.Count != 0))
                                                                    || _posters.Keys.Any(group => !_groups.ContainsKey(group)))
            throw new ResourceException("P_AffixBlackboard", "Invalid blackboard groups, keys or derivation parameters");
    }

    public bool Exists(uint group) => _groups.ContainsKey(group);
    public IReadOnlyList<PAffixBlackboard> Group(uint group) => _groups.GetValueOrDefault(group) ?? [];
    public PAffixBlackboard? Row(uint id) => _rows.GetValueOrDefault(id);
    public uint Poster(uint group) => _posters.GetValueOrDefault(group);
}
