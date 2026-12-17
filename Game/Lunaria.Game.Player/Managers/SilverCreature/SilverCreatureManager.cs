using Lunaria.Common;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record SilverCreatureState(ulong UniqId, uint GrowthId, uint ItemId, uint Level)
{
    public SilverCreatureInfo ToProto() => new() { UniqId = UniqId, SilverCreatureId = GrowthId, Level = Level };
}

public sealed partial class SilverCreatureManager(GameData assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<ulong, SilverCreatureState> __tracked_creatures = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, SilverCreatureState> _creatures { get; }
    private ulong __trackedInBattleUniqId;
    [Tracked]
    public partial ulong InBattleUniqId { get; private set; }

    public IReadOnlyDictionary<ulong, SilverCreatureState> Creatures => _creatures;
    public ulong TotalCost => _creatures.Values.Aggregate(0UL, (cost, creature) => cost + assets.SilverCreatures.Growth(creature.GrowthId)!.Cost);

    public void Load(IEnumerable<SilverCreatureState> saved, ulong inBattle, SliverCreatureInstituteInfo? institute, GuidManager guid)
    {
        _creatures.Clear();
        foreach (var creature in saved)
        {
            if (creature.UniqId == 0 || assets.SilverCreatures.GrowthOfItem(creature.ItemId) != creature.GrowthId) continue;
            _creatures.Add(creature.UniqId, creature);
            guid.Adopt(creature.UniqId);
        }
        InBattleUniqId = _creatures.ContainsKey(inBattle) ? inBattle : 0;
        LoadInstitute(institute);
        AcceptLoadedState();
    }

    public SCSilverCreatureRsp Query() => new() {
        Result = 0, SilverCreatureInfoList = { _creatures.Values.Select(creature => creature.ToProto()) },
        InBattleUniqId = InBattleUniqId, InstituteInfo = InstituteInfo()
    };

    public SCResSilverCreatureInBattleResult SetInBattle(ulong id)
    {
        var code = _creatures.ContainsKey(id) ? 0 : (int)EnmTextCode.EnmTextSilverCreatureNotFound;
        if (code == 0) InBattleUniqId = id;
        return new SCResSilverCreatureInBattleResult { Result = code, UniqId = id };
    }

    public SCResSilverCreatureLeaveBattleResult LeaveBattle()
    {
        var previous = InBattleUniqId;
        InBattleUniqId = 0;
        return new SCResSilverCreatureLeaveBattleResult { Result = 0, UniqId = previous };
    }

    public SilverCreatureInfo? TryCollect(uint item, GuidManager guid, uint worldLevel)
    {
        if (assets.SilverCreatures.GrowthOfItem(item) is not { } growthId) return null;
        var growth = assets.SilverCreatures.Growth(growthId)!;
        var capacity = Math.Min(assets.GlobalConfig.MaxSilverCreatureNum, (int)EnmSizeLimit.MaxSilverCreatureLen);
        if (_creatures.Count >= capacity || TotalCost + growth.Cost > (ulong)assets.GlobalConfig.MaxSilverCreatureCost) return null;
        var state = new SilverCreatureState(guid.Next(), growthId, item, assets.SilverCreatures.LevelAt(growthId, worldLevel));
        _creatures.Add(state.UniqId, state);
        return state.ToProto();
    }

    public IReadOnlyList<SilverCreatureInfo> RefreshLevels(uint worldLevel)
    {
        var updates = new List<SilverCreatureInfo>();
        foreach (var creature in _creatures.Values.ToArray())
        {
            var level = assets.SilverCreatures.LevelAt(creature.GrowthId, worldLevel);
            if (level == creature.Level) continue;
            var state = creature with { Level = level };
            _creatures[state.UniqId] = state;
            updates.Add(state.ToProto());
        }
        return updates;
    }

    public int CountOfGrowth(uint id) => _creatures.Values.Count(creature => creature.GrowthId == id);
}
