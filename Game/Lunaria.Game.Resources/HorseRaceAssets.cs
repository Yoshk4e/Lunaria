using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class HorseRaceAssets
{
    private readonly Dictionary<ulong, PHorseRaceTrack> _tracks;
    private readonly Dictionary<ulong, uint> _npcCounts;
    private readonly HashSet<uint> _banned;
    private readonly Dictionary<(ulong Track, EnmTrackRewardType Rank), IReadOnlyList<ItemGrant>> _rewards = [];
    private readonly Dictionary<ulong, IReadOnlyList<ItemGrant>> _replay = [];
    private readonly Dictionary<ulong, uint> _taskRiders;

    internal HorseRaceAssets(GameData data)
    {
        _tracks = data.PHorseRaceTrack.Values.ToDictionary(row => row.Id);

        _taskRiders = data.CHorseRaceTrack.Values.Where(row => uint.TryParse(row.DefaultRider, out _))
            .ToDictionary(row => row.Id, row => uint.Parse(row.DefaultRider));
        var rules = data.CHorseRacingTable.Values.ToDictionary(row => (ulong)row.Id);
        _npcCounts = _tracks.Values.ToDictionary(row => row.Id, row => checked((uint)rules[row.RuleId].AccompanyNpcIds.Count));

        _banned = data.PHorseRaceConstConfig.Values.Single(row => row.Key == "BannedCharacters").Value.Split(',')
            .Select(uint.Parse).ToHashSet();

        foreach (var row in _tracks.Values)
        {
            if (!Enum.IsDefined(row.TrackType) || !data.Maps.MapExists(row.MapId))
                throw new ResourceException("P_HorseRaceTrack.json", $"invalid track {row.Id}");

            var rank = EnmTrackRewardType._1St;

            foreach (var rewards in new[] { row.Reward1st, row.Reward2nd, row.Reward3rd })
            {
                _rewards[(row.Id, rank)] = RewardStrings.Parse(checked((uint)row.Id), rewards);
                rank++;
            }
            _replay[row.Id] = RewardStrings.Parse(checked((uint)row.Id), row.ReplayReward);
        }

        if (_rewards.Values.Concat(_replay.Values).SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("P_HorseRaceTrack.json", "unknown reward item");
    }

    public PHorseRaceTrack? Track(ulong id) => _tracks.GetValueOrDefault(id);
    public bool Banned(uint character) => _banned.Contains(character);

    public bool IsTaskRider(ulong track, uint character) => _tracks.GetValueOrDefault(track)?.TrackType == HorseTrackType.Task
                                                            && _taskRiders.GetValueOrDefault(track) == character;

    public uint NpcCount(ulong track) => _npcCounts[track];
    public IReadOnlyList<ItemGrant> Rewards(ulong track, EnmTrackRewardType rank) => _rewards[(track, rank)];

    public IReadOnlyList<ItemGrant> Replay(ulong track, uint times) =>
        _replay[track].Select(item => item with { Count = checked(item.Count * times) }).ToArray();
}
