using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record ButlerSkillState(uint Group, uint Level);

public sealed partial class ButlerManager(ButlerAssets assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, uint> __tracked_levels = [];
    [Tracked] private partial TrackedSortedDictionary<uint, uint> _levels { get; }
    public IReadOnlyList<ButlerSkillState> State => _levels.Select(row => new ButlerSkillState(row.Key, row.Value)).ToArray();

    public uint Level(uint group, Func<uint, bool> owned) => Math.Min(assets.Cap(group, owned),
        _levels.GetValueOrDefault(group, assets.Skill(group, 1)?.DefaultUnlock == true ? 1U : 0U));

    public IReadOnlyList<ButlerSkillData> SkillData(
        Func<uint, bool> owned,
        Func<PHouseInteriorButlerSkillTable, ulong> progress,
        DateTimeOffset now
    ) =>
        assets.Groups.Select(group => {
            var level = Level(group, owned);
            var cap = assets.Cap(group, owned);
            var next = level < cap ? assets.Skill(group, level + 1) : null;

            var data = new ButlerSkillData {
                SkillGroup = group, Level = level, LevelCap = cap,
                ConditionProgress = next is { SubType: not 0 } ? progress(next) : 0
            };

            if (assets.Skill(group, level) is { SkillEffectType: ButlerSkillEffect.WeeklyDungeon or ButlerSkillEffect.DungeonSweep } skill)
            {
                var total = ButlerAssets.DungeonRule(skill).Count;
                var remain = Remaining(skill, now);

                if (skill.SkillEffectType == ButlerSkillEffect.WeeklyDungeon)
                    data.WeeklyDungeon = new ButlerWeeklyDungeon { TotalCount = total, RemainCount = remain };
                else data.DungeonSweep = new ButlerDungeonSweep { TotalCount = total, RemainCount = remain };
            }
            return data;
        }).ToArray();

    public int CheckUpgrade(uint group, Func<uint, bool> owned, Func<PHouseInteriorButlerSkillTable, ulong> progress)
    {
        if (!assets.Supports(group)) return (int)EnmTextCode.EnmTextInvalidArgs;

        var cap = assets.Cap(group, owned);
        if (cap == 0) return (int)EnmTextCode.EnmTextHouseNotBuy;

        var level = Level(group, owned);
        if (level >= cap) return (int)EnmTextCode.EnmTextInvalidArgs;

        var next = assets.Skill(group, level + 1)!;
        return next.DefaultUnlock || next.SubType == 0 || progress(next) >= next.NeedCount ? 0 : (int)EnmTextCode.EnmTextInvalidArgs;
    }

    public void ApplyUpgrade(uint group, Func<uint, bool> owned) => _levels[group] = Level(group, owned) + 1;

    public uint RidingCostLevel(Func<uint, bool> owned) => Scalar(ButlerSkillEffect.HorseRidingCostReduce, owned);

    public void Load(IReadOnlyList<ButlerSkillState> saved)
    {
        if (saved.Count > (int)EnmSizeLimit.MaxHouseButlerSkillGroupNum || saved.Select(row => row.Group).Distinct().Count() != saved.Count
                                                                        || saved.Any(row =>
                                                                            !assets.Supports(row.Group) || row.Level == 0 ||
                                                                            row.Level > assets.Maximum(row.Group)))
            throw new InvalidDataException("Invalid saved butler skills");

        _levels.Clear();
        foreach (var row in saved) _levels[row.Group] = row.Level;
        AcceptLoadedState();
    }
}
