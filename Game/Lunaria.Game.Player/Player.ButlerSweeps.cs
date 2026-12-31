using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCDungeonsSweepRsp SweepDungeon(ulong id, uint count)
    {
        using var operation = BeginOperation();
        var reply = new SCDungeonsSweepRsp { DungeonsId = id };
        InstallQuestGates();
        var type = assets.Dungeons.Dungeon(id)?.DungeonTypeId;

        var skill = Butlers.Effects(Houses.IsOwned).FirstOrDefault(row => row.SkillEffectType == ButlerSkillEffect.DungeonSweep
                                                                          && type is {} dungeonType &&
                                                                          assets.Butlers.DungeonRule(row).DungeonTypes.Contains(dungeonType));

        if (count == 0 || skill is null || count > Butlers.Remaining(skill, UtcNow))
            reply.Result = (int)EnmTextCode.EnmTextDungeonsSweepCountNotEnough;
        else if (InWantedRun || Battles.Current is not null) reply.Result = (int)EnmTextCode.EnmTextDungeonsIn;
        else reply.Result = Dungeons.CheckSweep(id);
        if (reply.Result != 0) return reply;

        var rewards = Dungeons.Sweep(id, count, RandomSources.Loot);
        Butlers.Consume(skill!.SkillGroup, count, UtcNow);
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeDungeonsEnd);
        foreach (var notification in delivery.Presentation) _changes.Add(notification);
        Gameplay.Publish(new DungeonCleared(id, count));
        RecordButlerUse(skill.SkillGroup, count);
        reply.RemainCount = Butlers.Remaining(skill, UtcNow);
        reply.RewardList.AddRange(rewards.Select(item => new CmdItem { ItemId = item.ItemId, ItemNum = item.Count }));
        _changes.Add(Dungeons.ToDataNotification(UtcNow));
        return reply;
    }
}
