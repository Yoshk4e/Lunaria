using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed partial class ButlerAssets
{
    private readonly record struct HouseSkillCap(uint House, uint Level);

    private readonly Dictionary<(uint House, uint Group), uint> _houseCaps = [];
    private Dictionary<uint, HouseSkillCap[]> _capsByGroup = [];
    private readonly Dictionary<uint, ButlerPeriodicRule> _periodicRules = [];
    private readonly Dictionary<uint, ButlerDungeonRule> _dungeonRules = [];
    private readonly Dictionary<uint, uint> _scalarRules = [];

    private void IndexHouseCaps()
    {
        foreach (var house in _houses.Values)
            for (var index = 0; index < house.SkillGroupIdList.Count; index++)
            {
                var group = house.SkillGroupIdList[index];
                _houseCaps[(house.HouseId, group)] = Math.Min(house.SkillGroupLevelCapList[index], Maximum(group));
            }

        _capsByGroup = _houseCaps.GroupBy(pair => pair.Key.Group).ToDictionary(group => group.Key,
            group => group.Select(pair => new HouseSkillCap(pair.Key.House, pair.Value)).ToArray());
    }

    private void IndexSkillParameters()
    {
        foreach (var row in _groups.Values.SelectMany(rows => rows))
            switch (row.SkillEffectType)
            {
                case ButlerSkillEffect.GainItem or ButlerSkillEffect.ButlerAffinity or ButlerSkillEffect.ButlerExp:
                    _periodicRules[row.Id] = ParsePeriodic(row);
                    break;
                case ButlerSkillEffect.WeeklyDungeon or ButlerSkillEffect.DungeonSweep:
                    _dungeonRules[row.Id] = ParseDungeonRule(row);
                    break;
                case ButlerSkillEffect.IntelStaminaLimit or ButlerSkillEffect.HorseRidingCostReduce:
                    _scalarRules[row.Id] = Parse(row.SkillEffectParam.Single());
                    break;
            }
    }
}
