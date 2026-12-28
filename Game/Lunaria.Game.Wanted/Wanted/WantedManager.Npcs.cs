using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private bool HasNpc(WantedNpcType type, uint parameter) => Npcs()
        .Select(npc => assets.Wanted.Npc(npc.Id)).Any(npc => npc is not null && npc.NpcType == (uint)type && npc.Params == parameter);

    public IReadOnlyList<CmdNpcData> Npcs()
    {
        if (_run is not {} run) return [];

        var row = assets.Wanted.Event(run.Current.EventId)!;
        var active = row.StepStartAdd.ToHashSet();

        if (run.Current.EventDone)
        {
            active.ExceptWith(row.EventFinishRemove);
            active.UnionWith(row.EventFinishAdd);
        }
        // The client offers these for as long as their NPC is in the room. A finished adventure has no dialogue left, so
        // it would open an empty window the player cannot close.
        if (run.Current.Recovered) active.RemoveWhere(IsRecovery);
        if (!CanRedeem) active.RemoveWhere(id => assets.Wanted.Npc(id)?.NpcType == (uint)WantedNpcType.StaminaExchange);
        if (run.Current.EventDone) active.RemoveWhere(id => assets.Wanted.Npc(id)?.NpcType == (uint)WantedNpcType.Adventure);

        var result = active.Select(id => new CmdNpcData { Id = id, IsFinish = IsFinishedNpc(run, id) }).ToList();

        if (run.Current.EventDone)
            foreach (var eventId in run.NextEvents.Distinct())
                result.Add(new CmdNpcData { Id = assets.Wanted.Event(eventId)!.DoorNpcId, EventTo = eventId });
        return result;
    }

    private bool IsFinishedNpc(RunState run, uint id) => run.Current.EventDone
                                                         && assets.Wanted.Npc(id) is {} npc
                                                         && (WantedNpcType)npc.NpcType is not (WantedNpcType.Shop or WantedNpcType.RecoverHp
                                                         or WantedNpcType.Revive);

    public (int Result, SCWantedStepNtf? Step, IReadOnlyList<ItemGrant> Grants) InteractNpc(uint npcId)
    {
        if (_run is not {} run) return ((int)EnmTextCode.EnmTextWantedNotInWanted, null, []);

        if (Npcs().FirstOrDefault(npc => npc.Id == npcId) is not {} data || assets.Wanted.Npc(npcId) is not {} npc)
            return ((int)EnmTextCode.EnmTextWantedNpcNotExist, null, []);

        if (data.EventTo != 0)
        {
            if (run.Current.Awards.Any(award => !award.Chosen))
                return ((int)EnmTextCode.EnmTextWantedSelectAwardPending, null, []);

            var grants = AdvanceStep(run, data.EventTo);
            return (0, ToStepNotification(), grants);
        }
        if (data.IsFinish) return ((int)EnmTextCode.EnmTextWantedNpcNotInteract, null, []);

        if ((WantedNpcType)npc.NpcType is not (WantedNpcType.Story or WantedNpcType.TreasureChest))
            return ((int)EnmTextCode.EnmTextWantedNpcNotInteract, null, []);

        var completed = CompleteEvent(run);
        return (0, completed.Item2, completed.Item3);
    }

    private bool AwardUnlocked(uint lockType, uint parameter) => lockType switch {
        0 => true,
        1 => _finishes.GetValueOrDefault(parameter) > 0,
        2 => _run?.Effects.Nodes.Contains(parameter) == true,
        _ => false
    };

    private static ItemGrant ParseStepGrant(string value)
    {
        var pair = value.Split('=');

        if (pair.Length != 2 || !uint.TryParse(pair[0], out var item) || !uint.TryParse(pair[1], out var count))
            throw new ResourceException("P_WantedPosterStepCountTable.json", $"Invalid step reward {value}");

        return new ItemGrant(item, count);
    }
}
