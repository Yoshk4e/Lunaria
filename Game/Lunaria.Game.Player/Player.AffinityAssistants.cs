using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResAffinityAssistant AssignAffinityAssistant(ulong uid, uint position)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        var reply = new SCResAffinityAssistant { Result = CheckAffinityCharacter(uid) };
        if (reply.Result != 0) return reply;

        if (position != 0 && !assets.Affinity.IsAssistantPosition(position))
        {
            reply.Result = (int)EnmTextCode.EnmTextAffinityInvalidAssistantPos;
            return reply;
        }
        var changed = Affinities.AssignAssistant(uid, position);

        if (position != 0)
        {
            Affinities.RecordOfficeInvite(position, UtcNow);
            ApplyAffinityVisitorEvent(uid, AffinityEventType.SetAsAssistant, position);
        }
        reply.AffinityList.AddRange(changed.Select(row => ToAffinityInfo(row.Uid)));
        RefreshGlobalUnlocks();
        return reply;
    }
}
