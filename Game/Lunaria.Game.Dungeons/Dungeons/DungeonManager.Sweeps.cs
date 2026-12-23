using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Dungeons;

public sealed partial class DungeonManager
{
    public int CheckSweep(ulong id)
    {
        if (_current is not null) return (int)EnmTextCode.EnmTextDungeonsIn;
        if (assets.Dungeons.Dungeon(id) is not {} row) return (int)EnmTextCode.EnmTextDungeonsFail;
        if (_finishes.GetValueOrDefault(id) == 0) return (int)EnmTextCode.EnmTextDungeonsSweepNotFirstPass;

        var type = assets.Dungeons.TypeInstance(row.DungeonTypeId)!;

        return IsConditionMet(row.UnlockCondition) && IsConditionMet(type.UnlockCondition)
                                                   && IsConditionMet(assets.Dungeons.Group(row.DungeonGroupId)!.UnlockCondition) ?
            0 :
            (int)EnmTextCode.EnmTextDungeonsGroupCannotUnlock;
    }

    public IReadOnlyList<ItemGrant> Sweep(ulong id, uint count, Random random)
    {
        if (CheckSweep(id) != 0 || count == 0) throw new InvalidOperationException("Invalid dungeon sweep");

        var drop = Selection(id).SelectDropId;
        var rewards = new List<ItemGrant>();
        for (uint index = 0; index < count; index++) rewards.AddRange(assets.DungeonRewards.Roll(drop, random));
        _finishes[id] = checked(_finishes[id] + count);
        return rewards;
    }
}
