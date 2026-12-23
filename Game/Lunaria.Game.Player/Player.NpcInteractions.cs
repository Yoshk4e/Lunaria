using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCNpcInteractRecordGetData NpcInteractionData() => new() {
        Records = { Memories.Save.Interactions.Select(row => new NpcInteractRecordData { NpcId = row.Id, InteractState = row.State }) }
    };

    public SCNpcInteractRecordTrigger ReportNpcInteraction(NpcInteractRecordData? record)
    {
        using var operation = BeginOperation();
        var reply = new SCNpcInteractRecordTrigger();

        if (record is null)
        {
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return reply;
        }
        var current = Memories.InteractionState(record.NpcId);
        reply.Record = new() { NpcId = record.NpcId, InteractState = current };

        if (assets.Memories.Interaction(record.NpcId) is null)
            reply.Result = (int)EnmTextCode.EnmTextNpcInteractNpcNotConfigured;
        else if (record.InteractState is not (EnmNpcInteractRecordState.Started or EnmNpcInteractRecordState.Finished))
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        else if (current == EnmNpcInteractRecordState.Finished)
            reply.Result = (int)EnmTextCode.EnmTextNpcInteractAlreadyFinished;
        else if (record.InteractState == EnmNpcInteractRecordState.Finished && current != EnmNpcInteractRecordState.Started)
            reply.Result = (int)EnmTextCode.EnmTextNpcInteractNotStarted;
        else if (record.InteractState == EnmNpcInteractRecordState.Finished && assets.Memories.InteractionRewards(record.NpcId) is null)
            reply.Result = (int)EnmTextCode.EnmTextDataNotLoad;
        if (reply.Result != 0) return reply;

        var changed = Memories.RecordInteraction(record.NpcId, record.InteractState);
        reply.Record.InteractState = record.InteractState;

        if (record.InteractState == EnmNpcInteractRecordState.Finished)
        {
            var delivery = GrantRewards(assets.Memories.InteractionRewards(record.NpcId)!, EnmItemReason.EnmItemChangeNpcInteract);
            foreach (var message in delivery.Presentation) _changes.Add(message);
        }

        if (changed.Count > 0)
            _changes.Add(new SCCompendiumDataUpdateNotify { CompendiumList = { changed.Select(ToCompendiumInfo) } });
        return reply;
    }
}
