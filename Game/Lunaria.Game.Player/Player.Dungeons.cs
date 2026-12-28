using Lunaria.Game.Dungeons;
using Lunaria.Game.Logging;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public DungeonEntryOutcome EnterDungeon(ulong dungeonId, uint dropId, uint times)
    {
        using var operation = BeginOperation();
        times = Math.Max(1, times);
        InstallQuestGates();

        if (dungeonId > uint.MaxValue || InWantedRun || InAbyss || Battles.Current is not null)
            return new((int)EnmTextCode.EnmTextWrongParam, dungeonId, 0);

        var code = Dungeons.CheckEnter(dungeonId, UtcNow);
        if (code == 0) code = Dungeons.CheckSelection(dungeonId, dropId, times, UtcNow);
        if (code != 0) return new(code, dungeonId, 0);
        if (!PrepareDungeonTeam(dungeonId)) return new((int)EnmTextCode.EnmTextWrongParam, dungeonId, 0);

        var instance = assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(dungeonId)!.DungeonTypeId)!;
        var cost = instance.RewardMethod == DungeonRewardMethod.Direct ? (ulong)instance.VitalityCost * times : 0;

        if (cost > int.MaxValue || cost > 0 && SpendDungeonStamina((uint)cost, UtcNow) != 0)
            return new((int)EnmTextCode.EnmTextStaminaNotEnough, dungeonId, 0);

        Dungeons.Enter(dungeonId, dropId, times);
        // A dungeon on its own map runs without the client's house module, which asks for the house list again on return.
        if (assets.Maps.IsScriptedWorld(assets.Dungeons.Dungeon(dungeonId)!.MapId)) HoldHouseNotifications();
        ReconcileTemporaryTeam(notify: assets.Dungeons.Dungeon(dungeonId)!.MapId == Map.MapId);
        if (cost > 0) Gameplay.Publish(new StaminaChanged(Progress.Stamina));
        return new(0, dungeonId, (uint)cost);
    }

    public int AdoptDungeonCurrent(DungeonsCurrentData data)
    {
        using var operation = BeginOperation();
        if (InWantedRun || InAbyss || Battles.Current is not null) return (int)EnmTextCode.EnmTextWrongParam;

        var code = Dungeons.AdoptCurrent(data.DungeonsId, data.BattleId);
        if (code == 0) ReconcileTemporaryTeam();
        return code;
    }

    public SCDungeonsReplay ReplayDungeon(ulong id)
    {
        using var operation = BeginOperation();

        if (Battles.Current is not null || InWantedRun || InAbyss)
            return new() { Result = (int)EnmTextCode.EnmTextWrongParam, DungeonsId = id };

        var result = Dungeons.CheckReplay(id);
        if (result != 0) return new() { Result = result, DungeonsId = id };

        if (Dungeons.Current is not null)
        {
            Dungeons.RestartCurrent();

            if (ActiveTemporaryTeam is { Type: EnmTmpTeamType.Dungeon } active)
                ActiveTemporaryTeam = active with { Runs = DungeonRunVitals((uint)active.Source, active.Members) };
        } else
        {
            var selection = Dungeons.Selection(id);
            result = EnterDungeon(id, selection.SelectDropId, selection.ContinuousTimes).Code;
        }
        return new() { Result = result, DungeonsId = id, PlayId = result == 0 ? Dungeons.Current!.PlayId : 0 };
    }

    public (int Code, RewardDelivery? Delivery, HordeState? Horde) FinishDungeon(
        ulong dungeonId,
        bool victory,
        bool leave,
        uint hordeKills,
        bool replay
    )
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return ((int)EnmTextCode.EnmTextWrongParam, null, null);

        var first = Dungeons.Finishes.GetValueOrDefault(dungeonId) == 0;
        var result = Dungeons.Finish(dungeonId, victory, leave, hordeKills, RandomSources.Loot, UtcNow);
        if (result.Result != 0) return (result.Result, null, null);

        var trustMembers = CurrentTeamMembers().ToArray();
        ReconcileTemporaryTeam();
        var delivery = result.Settled ? GrantRewards(result.Rewards, result.Victory ? EnmItemReason.EnmItemChangeDungeonsEnd : default) : null;
        if (result.Victory) Gameplay.Publish(new DungeonCleared(dungeonId, result.ContinuousTimes, first, trustMembers));
        SettleDungeonStamina(result.StaminaPaid, result.Victory);

        Log.State("dungeon {DungeonId} settled, victory {Victory}, leave {Leave}, replay {Replay}, rewards {RewardLines}",
            dungeonId, result.Victory, leave, replay, result.Rewards.Count);
        return (0, delivery, result.Horde);
    }

    public SCDungeonsSelectRewardRsp SelectDungeonReward(ulong id, uint drop, uint times)
    {
        using var operation = BeginOperation();
        times = Math.Max(1, times);
        var result = Dungeons.SelectReward(id, drop, times, UtcNow);
        return new() { Result = result, DungeonsId = id, SelectDropId = drop, ContinuousTimes = times };
    }

    public SCDungeonsGroupUnlockRsp UnlockDungeonGroup(uint id)
    {
        using var operation = BeginOperation();
        InstallQuestGates();
        return new() { Result = Dungeons.UnlockGroup(id), DungeonsGroupId = id };
    }

    public readonly record struct DungeonEntryOutcome(int Code, ulong DungeonId, uint StaminaSpent);

    private void SettleDungeonStamina(uint cost, bool victory)
    {
        if (cost == 0) return;

        if (victory) Gameplay.Publish(new StaminaSpent(cost));
        else if (Progress.AddStamina(checked((int)cost), UtcNow) == 0)
            Gameplay.Publish(new StaminaChanged(Progress.Stamina));
    }

    private int SpendDungeonStamina(uint cost, DateTimeOffset now)
    {
        var before = Progress.Stamina;
        var code = Progress.SpendStamina(checked((int)cost), now);
        if (code != 0 && Progress.Stamina != before) Gameplay.Publish(new StaminaChanged(Progress.Stamina));
        return code;
    }
}
